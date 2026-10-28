using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;
using SchoolCRM.Tests;
using Xunit;

namespace SchoolCRM.UnitTests;

public sealed class TicketAttachmentTests
{
    [Theory]
    [InlineData("photo.jpg", "image/jpeg")] [InlineData("Фотография.JPEG", "image/jpeg")]
    [InlineData("Фото.PnG", "image/png")]
    public void ServerMetadataAndAllowedTypes(string name, string contentType)
    {
        var before = DateTime.UtcNow; var ticket = Guid.NewGuid(); var user = Guid.NewGuid();
        var bytes = contentType == "image/png" ? TicketImageFixtures.Png() : TicketImageFixtures.Jpeg();
        Assert.True(TicketImageValidation.IsValid(bytes, contentType));
        var attachment = TicketAttachment.Create(ticket, user, name, contentType, bytes);
        Assert.NotEqual(Guid.Empty, attachment.Id); Assert.Equal(ticket, attachment.TicketId); Assert.Equal(user, attachment.UploadedById);
        Assert.Equal(name, attachment.OriginalFileName); Assert.Equal(bytes.LongLength, attachment.SizeBytes); Assert.Equal(bytes, attachment.Content);
        Assert.InRange(attachment.CreatedAt, before, DateTime.UtcNow); Assert.Equal(DateTimeKind.Utc, attachment.CreatedAt.Kind);
        Assert.All(typeof(TicketAttachment).GetProperties().Where(p => p.SetMethod is not null), p => Assert.True(p.SetMethod!.IsPrivate));
    }
    [Theory]
    [InlineData("")] [InlineData(" ")] [InlineData("../a.jpg")] [InlineData("a\\b.png")]
    [InlineData("a\r.png")] [InlineData("a\n.png")] [InlineData("a\0.png")] [InlineData("a\u007f.png")]
    [InlineData("a\u2215b.png")] [InlineData("a\u202eb.png")] [InlineData("a.exe.jpg")]
    [InlineData("<script>.png")] [InlineData(" a.png")] [InlineData(".jpg")]
    public void RejectsUnsafeNames(string name) => Assert.False(TicketAttachment.ValidFileName(name));
    [Theory]
    [InlineData("a.svg")] [InlineData("a.html")] [InlineData("a.js")] [InlineData("a.exe")] [InlineData("a.bat")]
    [InlineData("a.cmd")] [InlineData("a.ps1")] [InlineData("a.php")] [InlineData("a.zip")] [InlineData("a.pdf")] [InlineData("a.docx")]
    public void RejectsUnsupportedExtensions(string name) => Assert.Null(TicketAttachment.AllowedContentType(name));
    [Fact]
    public void RejectsMetadataMismatchEmptyIdentifiersSizeAndOverlongNames()
    {
        var id = Guid.NewGuid(); var data = TicketImageFixtures.Png();
        foreach (var (ticket, author, name, type, bytes) in new[] {
            (Guid.Empty,id,"a.png","image/png",data), (id,Guid.Empty,"a.png","image/png",data),
            (id,id,"a.png","image/jpeg",data), (id,id,"a.png","application/octet-stream",data),
            (id,id,"a.png","image/png",Array.Empty<byte>()), (id,id,"a.png","image/png",new byte[TicketAttachment.MaxFileSize+1]),
            (id,id,new string('я',177)+".png","image/png",data) })
            Assert.Throws<ArgumentException>(() => TicketAttachment.Create(ticket,author,name,type,bytes));
        Assert.True(TicketAttachment.ValidFileName(new string('я',176)+".png"));
    }
    [Theory]
    [InlineData(0)] [InlineData(1)] [InlineData(TicketAttachment.MaxFileSize)] [InlineData(TicketAttachment.MaxFileSize+1)]
    public async Task BoundedReadCountsActualBytesRegardlessOfLengthProperty(int size)
    {
        using var source = new NonSeekable(new byte[size]); var result = await TicketAttachmentUpload.ReadAsync(source, default);
        if (size > TicketAttachment.MaxFileSize) Assert.Null(result); else Assert.Equal(size, result!.Length);
        Assert.InRange(source.PositionRead,0,TicketAttachment.MaxFileSize+1);
    }
    [Fact]
    public async Task CancellationAndInterruptedStreamDoNotProduceAFile()
    {
        using var source = new MemoryStream(new byte[100]); using var cancelled = new CancellationTokenSource(); cancelled.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => TicketAttachmentUpload.ReadAsync(source,cancelled.Token));
        using var broken = new BrokenStream(); await Assert.ThrowsAsync<IOException>(() => TicketAttachmentUpload.ReadAsync(broken,default));
    }
    [Fact]
    public void ContentValidationRejectsFakeMismatchedTruncatedAndCorruptedContainers()
    {
        var png = TicketImageFixtures.Png(); var jpeg = TicketImageFixtures.Jpeg();
        foreach (var bytes in new[] { Array.Empty<byte>(),new byte[1],"<svg/>"u8.ToArray(),png[..8],png[..^1],png.Concat(new byte[1]).ToArray(),jpeg[..^2] })
        { Assert.False(TicketImageValidation.IsValid(bytes,"image/png")); Assert.False(TicketImageValidation.IsValid(bytes,"image/jpeg")); }
        Assert.False(TicketImageValidation.IsValid(png,"image/jpeg")); Assert.False(TicketImageValidation.IsValid(jpeg,"image/png"));
        png[30] ^= 1; Assert.False(TicketImageValidation.IsValid(png,"image/png"));
        Assert.True(TicketImageValidation.IsValid(TicketImageFixtures.Png(TicketAttachment.MaxFileSize),"image/png"));
    }
    private sealed class NonSeekable(byte[] data) : Stream
    {
        public int PositionRead { get; private set; }
        public override bool CanRead => true; public override bool CanSeek => false; public override bool CanWrite => false;
        public override long Length => throw new NotSupportedException(); public override long Position { get => throw new NotSupportedException(); set => throw new NotSupportedException(); }
        public override ValueTask<int> ReadAsync(Memory<byte> buffer, CancellationToken token = default)
        { token.ThrowIfCancellationRequested(); var length = Math.Min(buffer.Length,data.Length-PositionRead); data.AsMemory(PositionRead,length).CopyTo(buffer); PositionRead += length; return ValueTask.FromResult(length); }
        public override int Read(byte[] buffer,int offset,int count) => throw new NotSupportedException(); public override void Flush()=>throw new NotSupportedException();
        public override long Seek(long offset,SeekOrigin origin)=>throw new NotSupportedException(); public override void SetLength(long value)=>throw new NotSupportedException(); public override void Write(byte[] buffer,int offset,int count)=>throw new NotSupportedException();
    }
    private sealed class BrokenStream : MemoryStream
    { public override ValueTask<int> ReadAsync(Memory<byte> buffer,CancellationToken token=default)=>throw new IOException("Synthetic interrupted transfer"); }
}
