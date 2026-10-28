using System.Buffers.Binary;
using System.IO.Compression;

namespace SchoolCRM.Tests;

// Generated one-pixel images, no user files or external image-processing dependency.
internal static class TicketImageFixtures
{
    public static byte[] Png(int? totalSize = null)
    {
        using var stream = new MemoryStream();
        stream.Write(new byte[] {137,80,78,71,13,10,26,10});
        Chunk(stream, "IHDR", new byte[] {0,0,0,1,0,0,0,1,8,2,0,0,0});
        using var compressed = new MemoryStream();
        using (var zlib = new ZLibStream(compressed, CompressionLevel.Fastest, leaveOpen: true)) zlib.Write(new byte[] {0,20,30,40});
        Chunk(stream, "IDAT", compressed.ToArray());
        if (totalSize is { } size) Chunk(stream, "paDd", new byte[size - (int)stream.Length - 24]);
        Chunk(stream, "IEND", []);
        return stream.ToArray();
    }
    private static void Chunk(Stream stream, string type, byte[] content)
    {
        Span<byte> number = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(number, content.Length); stream.Write(number);
        var typeBytes = System.Text.Encoding.ASCII.GetBytes(type); stream.Write(typeBytes); stream.Write(content);
        var crc = uint.MaxValue;
        foreach (var b in typeBytes.Concat(content))
        { crc ^= b; for (var i = 0; i < 8; i++) crc = (crc >> 1) ^ ((crc & 1) == 0 ? 0 : 0xedb88320u); }
        BinaryPrimitives.WriteUInt32BigEndian(number, ~crc); stream.Write(number);
    }
    public static byte[] Jpeg()
    {
        using var stream = new MemoryStream(); stream.Write(new byte[] {0xff,0xd8});
        void Segment(byte marker, byte[] data)
        { stream.WriteByte(0xff); stream.WriteByte(marker); stream.WriteByte((byte)((data.Length + 2) >> 8)); stream.WriteByte((byte)(data.Length + 2)); stream.Write(data); }
        Segment(0xdb, new byte[] {0}.Concat(Enumerable.Repeat((byte)1,64)).ToArray());
        Segment(0xc0, [8,0,1,0,1,1,1,0x11,0]);
        Segment(0xc4, new byte[] {0,1}.Concat(new byte[15]).Concat(new byte[] {0}).ToArray());
        Segment(0xc4, new byte[] {0x10,1}.Concat(new byte[15]).Concat(new byte[] {0}).ToArray());
        Segment(0xda, [1,1,0,0,63,0]);
        stream.Write(new byte[] {0x3f,0xff,0xd9}); return stream.ToArray();
    }
}
