using System.Buffers;
using SchoolCRM.Domain.Tickets;

namespace SchoolCRM.Application.Tickets;

public static class TicketAttachmentUpload
{
    public static async Task<byte[]?> ReadAsync(Stream stream, CancellationToken token)
    {
        using var buffer = new MemoryStream();
        var chunk = ArrayPool<byte>.Shared.Rent(64 * 1024);
        try
        {
            while (true)
            {
                var count = await stream.ReadAsync(chunk.AsMemory(0, Math.Min(chunk.Length, TicketAttachment.MaxFileSize + 1 - (int)buffer.Length)), token);
                if (count == 0) return buffer.ToArray();
                if (buffer.Length + count > TicketAttachment.MaxFileSize) return null;
                if (buffer.Capacity < buffer.Length + count) buffer.Capacity = Math.Min(TicketAttachment.MaxFileSize, Math.Max((int)buffer.Length + count, buffer.Capacity * 2));
                buffer.Write(chunk, 0, count);
            }
        }
        finally { ArrayPool<byte>.Shared.Return(chunk, clearArray: true); }
    }
}
