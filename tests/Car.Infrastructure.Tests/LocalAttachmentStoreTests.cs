using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;
using Car.Infrastructure.Attachments;

namespace Car.Infrastructure.Tests;

public sealed class LocalAttachmentStoreTests : IDisposable
{
    private readonly string testRoot = Path.Combine(
        Path.GetTempPath(),
        $"car-attachment-tests-{Guid.NewGuid():N}");
    private readonly Guid carId = Guid.NewGuid();
    private readonly Guid attachmentId = Guid.NewGuid();

    [Fact]
    public async Task SaveAsync_StoresUnderGuidPathAndComputesSha256()
    {
        var store = CreateStore();
        var bytes = Encoding.ASCII.GetBytes("%PDF-1.7\nsynthetic test document");

        var saved = await store.SaveAsync(
            carId,
            attachmentId,
            ".pdf",
            new MemoryStream(bytes),
            CancellationToken.None);

        Assert.Equal($"{carId:D}/{attachmentId:D}", saved.StoredName);
        Assert.Equal(bytes.Length, saved.SizeBytes);
        Assert.Equal(Convert.ToHexString(SHA256.HashData(bytes)), saved.Sha256);
        Assert.True(File.Exists(Path.Combine(testRoot, "attachments", carId.ToString("D"), attachmentId.ToString("D"))));
    }

    [Fact]
    public async Task SaveAsync_RejectsExecutableRenamedAsPdfAndLeavesNoFile()
    {
        var store = CreateStore();
        var executable = new byte[] { 0x4D, 0x5A, 0x90, 0x00, 0x03, 0x00 };

        await Assert.ThrowsAsync<InvalidAttachmentContentException>(() =>
            store.SaveAsync(
                carId,
                attachmentId,
                ".pdf",
                new MemoryStream(executable),
                CancellationToken.None));

        Assert.False(File.Exists(Path.Combine(
            testRoot,
            "attachments",
            carId.ToString("D"),
            attachmentId.ToString("D"))));
    }

    [Fact]
    public async Task SaveAsync_RejectsZipWithoutTheExpectedOfficeDocumentPart()
    {
        var store = CreateStore();
        using var content = new MemoryStream();
        using (var archive = new ZipArchive(content, ZipArchiveMode.Create, leaveOpen: true))
        {
            archive.CreateEntry("[Content_Types].xml");
            archive.CreateEntry("not-a-word-document.xml");
        }

        content.Position = 0;
        await Assert.ThrowsAsync<InvalidAttachmentContentException>(() =>
            store.SaveAsync(carId, attachmentId, ".docx", content, CancellationToken.None));
    }

    [Fact]
    public async Task SaveAsync_RejectsFilesLargerThan25MiB()
    {
        var store = CreateStore();
        var bytes = new byte[(int)LocalAttachmentStore.MaxFileSizeBytes + 1];
        "%PDF-"u8.CopyTo(bytes);

        await Assert.ThrowsAsync<AttachmentTooLargeException>(() =>
            store.SaveAsync(carId, attachmentId, ".pdf", new MemoryStream(bytes), CancellationToken.None));
    }

    [Fact]
    public void Constructor_RejectsStorageInsideWebRoot()
    {
        var webRoot = Path.Combine(testRoot, "wwwroot");

        var exception = Assert.Throws<InvalidOperationException>(() =>
            new LocalAttachmentStore(Path.Combine(webRoot, "attachments"), webRoot));

        Assert.Contains("outside the web root", exception.Message, StringComparison.Ordinal);
    }

    public void Dispose()
    {
        if (Directory.Exists(testRoot))
        {
            Directory.Delete(testRoot, recursive: true);
        }
    }

    private LocalAttachmentStore CreateStore() =>
        new(Path.Combine(testRoot, "attachments"), Path.Combine(testRoot, "wwwroot"));
}
