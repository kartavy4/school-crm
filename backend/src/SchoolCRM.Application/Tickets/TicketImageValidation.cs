using System.Buffers.Binary;

namespace SchoolCRM.Application.Tickets;

// Container validation only. No pixel decoding, sanitization or malware scanning is claimed.
// Even a structurally valid image remains untrusted and is served only as an attachment.
public static class TicketImageValidation
{
    public static bool IsValid(ReadOnlySpan<byte> data, string contentType) => contentType switch
    { "image/png" => Png(data), "image/jpeg" => Jpeg(data), _ => false };

    private static bool Png(ReadOnlySpan<byte> data)
    {
        if (data.Length < 57 || !data[..8].SequenceEqual(new byte[] { 137,80,78,71,13,10,26,10 })) return false;
        var offset = 8; var header = false; var palette = false; var image = false; var imageEnded = false;
        byte color = 0; byte depth = 0; byte zlibHeader = 0; var compressedBytes = 0;
        while (offset <= data.Length - 12)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data[offset..]);
            if (length > (uint)(data.Length - offset - 12)) return false;
            var size = (int)length;
            var type = data.Slice(offset + 4, 4); var body = data.Slice(offset + 8, size);
            foreach (var c in type) if (c is not (>= 65 and <= 90 or >= 97 and <= 122)) return false;
            if ((type[2] & 32) != 0 || Crc(data.Slice(offset + 4, size + 4)) != BinaryPrimitives.ReadUInt32BigEndian(data[(offset + 8 + size)..])) return false;
            if (!header && !type.SequenceEqual("IHDR"u8)) return false;
            if (type.SequenceEqual("IHDR"u8))
            {
                if (header || size != 13 || BinaryPrimitives.ReadUInt32BigEndian(body) is 0 or > 0x7fffffff ||
                    BinaryPrimitives.ReadUInt32BigEndian(body[4..]) is 0 or > 0x7fffffff) return false;
                depth = body[8]; color = body[9];
                if (!(color switch { 0 => depth is 1 or 2 or 4 or 8 or 16, 2 or 4 or 6 => depth is 8 or 16, 3 => depth is 1 or 2 or 4 or 8, _ => false }) ||
                    body[10] != 0 || body[11] != 0 || body[12] > 1) return false;
                header = true;
            }
            else if (type.SequenceEqual("PLTE"u8))
            {
                if (palette || image || color is 0 or 4 || size == 0 || size % 3 != 0 || size > 768 || (color == 3 && size / 3 > 1 << depth)) return false;
                palette = true;
            }
            else if (type.SequenceEqual("IDAT"u8))
            {
                if (imageEnded || (color == 3 && !palette)) return false;
                for (var i = 0; i < Math.Min(size, 2 - Math.Min(2, compressedBytes)); i++)
                {
                    var value = body[i];
                    if (compressedBytes + i == 0) { if ((value & 15) != 8 || value >> 4 > 7) return false; zlibHeader = value; }
                    else if (((zlibHeader << 8) + value) % 31 != 0 || (value & 32) != 0) return false;
                }
                compressedBytes += size;
                if (size > 0) image = true;
            }
            else if (type.SequenceEqual("IEND"u8)) return size == 0 && image && compressedBytes >= 6 && offset + 12 == data.Length;
            else
            {
                if ((type[0] & 32) == 0) return false; // Unknown critical chunk.
                if (image) imageEnded = true;
            }
            offset += size + 12;
        }
        return false;
    }

    private static uint Crc(ReadOnlySpan<byte> data)
    {
        var crc = uint.MaxValue;
        foreach (var b in data)
        {
            crc ^= b;
            for (var bit = 0; bit < 8; bit++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u);
        }
        return ~crc;
    }

    private static bool Jpeg(ReadOnlySpan<byte> data)
    {
        if (data.Length < 4 || data[0] != 0xff || data[1] != 0xd8) return false;
        var offset = 2; var frame = false; var scan = false; var quantization = false; var huffman = false;
        var components = 0;
        while (offset < data.Length)
        {
            if (data[offset++] != 0xff) return false;
            while (offset < data.Length && data[offset] == 0xff) offset++;
            if (offset == data.Length) return false;
            var marker = data[offset++];
            if (marker == 0xd9) return frame && scan && offset == data.Length;
            if (marker is 0 or 0xd8 or >= 0xd0 and <= 0xd7) return false;
            if (offset > data.Length - 2) return false;
            var length = BinaryPrimitives.ReadUInt16BigEndian(data[offset..]);
            if (length < 2 || length > data.Length - offset) return false;
            var body = data.Slice(offset + 2, length - 2);
            offset += length;
            if (marker is 0xc0 or 0xc1 or 0xc2)
            {
                if (frame || body.Length < 6 || body[0] != 8 || BinaryPrimitives.ReadUInt16BigEndian(body[1..]) == 0 || BinaryPrimitives.ReadUInt16BigEndian(body[3..]) == 0) return false;
                components = body[5];
                if (components is < 1 or > 4 || body.Length != 6 + 3 * components) return false;
                for (var i = 0; i < components; i++)
                    if (body[7 + i * 3] >> 4 is < 1 or > 4 || (body[7 + i * 3] & 15) is < 1 or > 4 || body[8 + i * 3] > 3) return false;
                frame = true;
            }
            else if (marker == 0xdb) { if (!Quantization(body)) return false; quantization = true; }
            else if (marker == 0xc4) { if (!Huffman(body)) return false; huffman = true; }
            else if (marker == 0xda)
            {
                if (!frame || !quantization || !huffman || body.Length < 6 || body[0] < 1 || body[0] > components || body.Length != 4 + 2 * body[0]) return false;
                scan = true;
                // Skip entropy-coded bytes, recognizing stuffing and restart markers without decoding pixels.
                var entropy = false;
                while (offset < data.Length)
                {
                    if (data[offset] != 0xff) { entropy = true; offset++; continue; }
                    if (offset + 1 == data.Length) return false;
                    if (data[offset + 1] == 0) { entropy = true; offset += 2; continue; }
                    if (data[offset + 1] is >= 0xd0 and <= 0xd7) { offset += 2; continue; }
                    break;
                }
                if (!entropy) return false;
            }
            else if (marker == 0xdd) { if (body.Length != 2) return false; }
            else if (marker is not (>= 0xe0 and <= 0xef or 0xfe)) return false;
        }
        return false;
    }

    private static bool Quantization(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return false;
        while (!data.IsEmpty)
        {
            var precision = data[0] >> 4;
            var length = 1 + 64 * (precision + 1);
            if (precision > 1 || (data[0] & 15) > 3 || data.Length < length) return false;
            data = data[length..];
        }
        return true;
    }
    private static bool Huffman(ReadOnlySpan<byte> data)
    {
        if (data.IsEmpty) return false;
        while (!data.IsEmpty)
        {
            if (data.Length < 17 || data[0] >> 4 > 1 || (data[0] & 15) > 3) return false;
            var symbols = 0;
            for (var i = 1; i <= 16; i++) symbols += data[i];
            if (symbols is < 1 or > 256 || data.Length < 17 + symbols) return false;
            data = data[(17 + symbols)..];
        }
        return true;
    }
}
