using System.IO.Compression;
using System.Security.Cryptography;
using System.Text;

namespace Car.Infrastructure.Attachments;

public sealed class LocalAttachmentStore : IAttachmentStore
{
    public const long MaxFileSizeBytes = 25L * 1024 * 1024;
    private static readonly byte[] PngSignature = [137, 80, 78, 71, 13, 10, 26, 10];
    private readonly string storageRoot;

    public LocalAttachmentStore(string storageRootPath, string webRootPath)
    {
        storageRoot = Path.GetFullPath(storageRootPath);
        var webRoot = Path.GetFullPath(webRootPath);
        if (IsSameOrChildPath(webRoot, storageRoot))
        {
            throw new InvalidOperationException("Attachment storage must be outside the web root.");
        }

        Directory.CreateDirectory(storageRoot);
    }

    public async Task<StoredAttachment> SaveAsync(
        Guid carId,
        Guid attachmentId,
        string extension,
        Stream content,
        CancellationToken cancellationToken)
    {
        if (string.IsNullOrWhiteSpace(extension))
        {
            throw new InvalidAttachmentContentException("The file extension is not supported.");
        }

        var carDirectory = GetCarDirectory(carId);
        Directory.CreateDirectory(carDirectory);
        var finalPath = GetFilePath(carId, attachmentId);
        var temporaryPath = Path.Combine(carDirectory, $"{Guid.NewGuid():N}.upload");
        var signature = new byte[64];
        var signatureLength = 0;
        long size = 0;
        using var hash = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);

        try
        {
            await using (var output = new FileStream(
                temporaryPath,
                FileMode.CreateNew,
                FileAccess.Write,
                FileShare.None,
                81_920,
                FileOptions.Asynchronous | FileOptions.SequentialScan))
            {
                var buffer = new byte[81_920];
                int bytesRead;
                while ((bytesRead = await content.ReadAsync(buffer.AsMemory(), cancellationToken)) > 0)
                {
                    if (size > MaxFileSizeBytes - bytesRead)
                    {
                        throw new AttachmentTooLargeException();
                    }

                    if (signatureLength < signature.Length)
                    {
                        var prefixLength = Math.Min(bytesRead, signature.Length - signatureLength);
                        buffer.AsSpan(0, prefixLength).CopyTo(signature.AsSpan(signatureLength));
                        signatureLength += prefixLength;
                    }

                    hash.AppendData(buffer, 0, bytesRead);
                    await output.WriteAsync(buffer.AsMemory(0, bytesRead), cancellationToken);
                    size += bytesRead;
                }

                await output.FlushAsync(cancellationToken);
            }

            if (size == 0 || !await HasValidSignatureAsync(
                    temporaryPath,
                    extension,
                    signature.AsMemory(0, signatureLength),
                    cancellationToken))
            {
                throw new InvalidAttachmentContentException(
                    "The file content does not match the selected file type.");
            }

            File.Move(temporaryPath, finalPath);
            return new StoredAttachment(
                $"{carId:D}/{attachmentId:D}",
                size,
                Convert.ToHexString(hash.GetHashAndReset()));
        }
        finally
        {
            if (File.Exists(temporaryPath))
            {
                File.Delete(temporaryPath);
            }
        }
    }

    public Task<Stream> OpenReadAsync(
        Guid carId,
        Guid attachmentId,
        CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        Stream stream = new FileStream(
            GetFilePath(carId, attachmentId),
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            81_920,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        return Task.FromResult(stream);
    }

    public Task DeleteAsync(Guid carId, Guid attachmentId, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();
        File.Delete(GetFilePath(carId, attachmentId));
        return Task.CompletedTask;
    }

    private string GetCarDirectory(Guid carId) =>
        Path.Combine(storageRoot, carId.ToString("D"));

    private string GetFilePath(Guid carId, Guid attachmentId) =>
        Path.Combine(GetCarDirectory(carId), attachmentId.ToString("D"));

    private static bool IsSameOrChildPath(string parent, string candidate)
    {
        var relativePath = Path.GetRelativePath(parent, candidate);
        return relativePath == "."
            || (!Path.IsPathRooted(relativePath)
                && relativePath != ".."
                && !relativePath.StartsWith($"..{Path.DirectorySeparatorChar}", StringComparison.Ordinal));
    }

    private static async Task<bool> HasValidSignatureAsync(
        string path,
        string extension,
        ReadOnlyMemory<byte> signature,
        CancellationToken cancellationToken)
    {
        switch (extension)
        {
            case ".jpg":
                return signature.Length >= 3
                    && signature.Span[0] == 0xFF
                    && signature.Span[1] == 0xD8
                    && signature.Span[2] == 0xFF;
            case ".png":
                return signature.Span.StartsWith(PngSignature);
            case ".heic":
                return IsHeicSignature(signature.Span);
            case ".pdf":
                return signature.Span.StartsWith("%PDF-"u8);
            case ".docx":
                return HasZipSignature(signature.Span)
                    && IsOpenXmlPackage(path, "word/document.xml");
            case ".xlsx":
                return HasZipSignature(signature.Span)
                    && IsOpenXmlPackage(path, "xl/workbook.xml");
            case ".pptx":
                return HasZipSignature(signature.Span)
                    && IsOpenXmlPackage(path, "ppt/presentation.xml");
            case ".txt":
            case ".csv":
                return await IsTextFileAsync(path, cancellationToken);
            default:
                return false;
        }
    }

    private static bool IsHeicSignature(ReadOnlySpan<byte> signature)
    {
        if (signature.Length < 16 || !signature.Slice(4, 4).SequenceEqual("ftyp"u8))
        {
            return false;
        }

        return IsHeicBrand(signature.Slice(8, 4))
            || CompatibleBrandsContainHeicBrand(signature);
    }

    private static bool CompatibleBrandsContainHeicBrand(ReadOnlySpan<byte> signature)
    {
        for (var offset = 16; offset + 4 <= signature.Length; offset += 4)
        {
            if (IsHeicBrand(signature.Slice(offset, 4)))
            {
                return true;
            }
        }

        return false;
    }

    private static bool IsHeicBrand(ReadOnlySpan<byte> brand) =>
        brand.SequenceEqual("heic"u8)
        || brand.SequenceEqual("heix"u8)
        || brand.SequenceEqual("hevc"u8)
        || brand.SequenceEqual("hevx"u8)
        || brand.SequenceEqual("mif1"u8)
        || brand.SequenceEqual("msf1"u8);

    private static bool HasZipSignature(ReadOnlySpan<byte> signature) =>
        signature.Length >= 4
        && signature[0] == 0x50
        && signature[1] == 0x4B
        && signature[2] == 0x03
        && signature[3] == 0x04;

    private static bool IsOpenXmlPackage(string path, string requiredPart)
    {
        try
        {
            using var file = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read);
            using var archive = new ZipArchive(file, ZipArchiveMode.Read);
            return archive.GetEntry("[Content_Types].xml") is not null
                && archive.GetEntry(requiredPart) is not null;
        }
        catch (InvalidDataException)
        {
            return false;
        }
    }

    private static async Task<bool> IsTextFileAsync(string path, CancellationToken cancellationToken)
    {
        await using var file = new FileStream(
            path,
            FileMode.Open,
            FileAccess.Read,
            FileShare.Read,
            4_096,
            FileOptions.Asynchronous | FileOptions.SequentialScan);
        using var reader = new StreamReader(file, Encoding.UTF8, detectEncodingFromByteOrderMarks: true);
        var characters = new char[4_096];
        int charactersRead;
        while ((charactersRead = await reader.ReadAsync(characters.AsMemory(), cancellationToken)) > 0)
        {
            for (var index = 0; index < charactersRead; index++)
            {
                var character = characters[index];
                if (char.IsControl(character) && character is not '\t' and not '\r' and not '\n' and not '\f')
                {
                    return false;
                }
            }
        }

        return true;
    }
}
