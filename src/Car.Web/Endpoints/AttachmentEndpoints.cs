using System.Security.Claims;
using Car.Domain.Workflow;
using Car.Infrastructure.Attachments;
using Car.Web.Contracts;
using Car.Web.Services;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.Http.HttpResults;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;

namespace Car.Web.Endpoints;

public static class AttachmentEndpoints
{
    private const int MaxFilesPerCar = 20;
    private const long MultipartOverheadAllowance = 1024 * 1024;

    private static readonly IReadOnlyDictionary<string, string> ContentTypes =
        new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            [".jpg"] = "image/jpeg",
            [".png"] = "image/png",
            [".heic"] = "image/heic",
            [".pdf"] = "application/pdf",
            [".docx"] = "application/vnd.openxmlformats-officedocument.wordprocessingml.document",
            [".xlsx"] = "application/vnd.openxmlformats-officedocument.spreadsheetml.sheet",
            [".pptx"] = "application/vnd.openxmlformats-officedocument.presentationml.presentation",
            [".txt"] = "text/plain",
            [".csv"] = "text/csv"
        };

    public static void MapAttachmentEndpoints(this WebApplication app)
    {
        var group = app.MapGroup("/api/v1/cars/{id:guid}/attachments")
            .RequireAuthorization("CarRole")
            .WithTags("Attachments");

        group.MapPost("", UploadAsync)
            .WithName("UploadCarAttachments")
            .WithSummary("Upload one or more files to a CAR.")
            .WithDescription(
                "Accepts multipart/form-data with file parts. Each file is limited to 25 MB; a CAR can have at most 20 attachments.")
            .Produces<IReadOnlyList<AttachmentResponse>>(StatusCodes.Status201Created)
            .ProducesProblem(StatusCodes.Status400BadRequest)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound)
            .ProducesProblem(StatusCodes.Status409Conflict)
            .ProducesProblem(StatusCodes.Status413PayloadTooLarge);

        group.MapGet("", ListAsync)
            .WithName("ListCarAttachments")
            .WithSummary("List active attachments for a CAR.")
            .WithDescription("Returns authorized attachment metadata; files remain available only through the download endpoint.")
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapGet("/{attachmentId:guid}", DownloadAsync)
            .WithName("DownloadCarAttachment")
            .WithSummary("Download an attachment through the authorized API.")
            .WithDescription("The response is an attachment download and includes the nosniff security header.")
            .Produces(StatusCodes.Status200OK)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);

        group.MapDelete("/{attachmentId:guid}", RemoveAsync)
            .WithName("RemoveCarAttachment")
            .WithSummary("Soft-delete an attachment from a CAR.")
            .WithDescription("The stored file is retained for audit. Closed and Cancelled CARs are read-only.")
            .Produces(StatusCodes.Status204NoContent)
            .ProducesProblem(StatusCodes.Status403Forbidden)
            .ProducesProblem(StatusCodes.Status404NotFound);
    }

    private static async Task<Ok<IReadOnlyList<AttachmentResponse>>> ListAsync(
        Guid id,
        IAttachmentService attachmentService,
        CancellationToken cancellationToken) =>
        TypedResults.Ok(await attachmentService.ListAsync(id, cancellationToken));

    private static async Task<Created<IReadOnlyList<AttachmentResponse>>> UploadAsync(
        Guid id,
        HttpContext httpContext,
        IAttachmentService attachmentService,
        IAttachmentStore attachmentStore,
        ILoggerFactory loggerFactory,
        CancellationToken cancellationToken)
    {
        var logger = loggerFactory.CreateLogger(nameof(AttachmentEndpoints));
        var requestLimit = LocalAttachmentStore.MaxFileSizeBytes * MaxFilesPerCar
            + MultipartOverheadAllowance;
        var requestSizeFeature = httpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
        if (requestSizeFeature is { IsReadOnly: false })
        {
            requestSizeFeature.MaxRequestBodySize = requestLimit;
        }

        if (httpContext.Request.ContentLength is long contentLength && contentLength > requestLimit)
        {
            throw CarApiException.PayloadTooLarge("The multipart request is too large.");
        }

        var contentType = httpContext.Request.ContentType;
        if (!MediaTypeHeaderValue.TryParse(contentType, out var mediaType)
            || !string.Equals(mediaType.MediaType.Value, "multipart/form-data", StringComparison.OrdinalIgnoreCase))
        {
            throw CarApiException.BadRequest("The request must use multipart/form-data.");
        }

        var boundary = HeaderUtilities.RemoveQuotes(mediaType.Boundary).Value;
        if (string.IsNullOrWhiteSpace(boundary) || boundary.Length > 128)
        {
            throw CarApiException.BadRequest("The multipart request has an invalid boundary.");
        }

        var userId = GetUserId(httpContext.User);
        var roles = GetCarRoles(httpContext.User);
        await attachmentService.EnsureCanUploadAsync(id, userId, roles, cancellationToken);
        var stagedAttachments = new List<PendingAttachment>();

        try
        {
            var reader = new MultipartReader(boundary, httpContext.Request.Body);
            MultipartSection? section;
            while ((section = await reader.ReadNextSectionAsync(cancellationToken)) is not null)
            {
                var fileName = GetFileName(section);
                var extension = Path.GetExtension(fileName).ToLowerInvariant();
                if (!ContentTypes.TryGetValue(extension, out var fileContentType))
                {
                    throw CarApiException.BadRequest(
                        "Allowed file types are JPG, PNG, HEIC, PDF, DOCX, XLSX, PPTX, TXT, and CSV.",
                        "FileName");
                }

                if (stagedAttachments.Count == MaxFilesPerCar)
                {
                    throw CarApiException.BadRequest("A single upload request cannot contain more than 20 files.");
                }

                var attachmentId = Guid.NewGuid();
                StoredAttachment stored;
                try
                {
                    stored = await attachmentStore.SaveAsync(
                        id,
                        attachmentId,
                        extension,
                        section.Body,
                        cancellationToken);
                }
                catch (AttachmentTooLargeException)
                {
                    throw CarApiException.PayloadTooLarge(
                        "Each attachment must be 25 MB or smaller.");
                }
                catch (InvalidAttachmentContentException exception)
                {
                    throw CarApiException.BadRequest(exception.Message, "FileName");
                }

                stagedAttachments.Add(new PendingAttachment(
                    attachmentId,
                    fileName,
                    fileContentType,
                    stored.SizeBytes,
                    stored.Sha256,
                    stored.StoredName));
            }

            if (stagedAttachments.Count == 0)
            {
                throw CarApiException.BadRequest("At least one file is required.");
            }

            var attachments = await attachmentService.AddAsync(
                id,
                userId,
                roles,
                stagedAttachments,
                cancellationToken);
            return TypedResults.Created($"/api/v1/cars/{id:D}/attachments", attachments);
        }
        catch (Exception uploadException)
        {
            var cleanupErrors = new List<Exception>();
            foreach (var attachment in stagedAttachments)
            {
                try
                {
                    await attachmentStore.DeleteAsync(id, attachment.Id, CancellationToken.None);
                }
                catch (Exception cleanupException)
                {
                    logger.LogError(
                        cleanupException,
                        "Failed to clean up staged attachment {AttachmentId} for CAR {CarId}.",
                        attachment.Id,
                        id);
                    cleanupErrors.Add(cleanupException);
                }
            }

            if (cleanupErrors.Count > 0)
            {
                throw new AggregateException(
                    "The attachment upload failed and staged-file cleanup was incomplete.",
                    [uploadException, .. cleanupErrors]);
            }

            if (uploadException is InvalidDataException)
            {
                throw CarApiException.BadRequest("The multipart request is invalid.");
            }

            throw;
        }
    }

    private static async Task<FileStreamHttpResult> DownloadAsync(
        Guid id,
        Guid attachmentId,
        HttpContext httpContext,
        IAttachmentService attachmentService,
        CancellationToken cancellationToken)
    {
        var attachment = await attachmentService.GetAsync(id, attachmentId, cancellationToken);
        httpContext.Response.Headers.XContentTypeOptions = "nosniff";
        return TypedResults.Stream(
            attachment.Content,
            attachment.ContentType,
            attachment.FileName);
    }

    private static async Task<NoContent> RemoveAsync(
        Guid id,
        Guid attachmentId,
        ClaimsPrincipal principal,
        IAttachmentService attachmentService,
        CancellationToken cancellationToken)
    {
        await attachmentService.RemoveAsync(
            id,
            attachmentId,
            GetUserId(principal),
            GetCarRoles(principal),
            cancellationToken);
        return TypedResults.NoContent();
    }

    private static string GetFileName(MultipartSection section)
    {
        if (!ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition)
            || !string.Equals(disposition.DispositionType.Value, "form-data", StringComparison.OrdinalIgnoreCase))
        {
            throw CarApiException.BadRequest("Each multipart section must contain a file.");
        }

        var rawFileName = disposition.FileNameStar.HasValue
            ? HeaderUtilities.RemoveQuotes(disposition.FileNameStar).Value
            : HeaderUtilities.RemoveQuotes(disposition.FileName).Value;
        if (string.IsNullOrWhiteSpace(rawFileName))
        {
            throw CarApiException.BadRequest("Each multipart section must contain a file name.");
        }

        var fileName = rawFileName.Replace('\\', '/').Split('/').Last();
        fileName = new string(fileName.Where(character => !char.IsControl(character)).ToArray()).Trim();
        if (fileName.Length is 0 or > 255)
        {
            throw CarApiException.BadRequest("The file name must be between 1 and 255 characters.", "FileName");
        }

        return fileName;
    }

    private static string GetUserId(ClaimsPrincipal principal) =>
        principal.FindFirstValue("sub") is { Length: > 0 } userId
            ? userId
            : throw CarApiException.Forbidden();

    private static IReadOnlySet<CarRole> GetCarRoles(ClaimsPrincipal principal) =>
        principal.FindAll("role")
            .Select(claim => claim.Value switch
            {
                "Car.Initiator" => CarRole.Initiator,
                "Car.Owner" => CarRole.Owner,
                "Car.Approver" => CarRole.Approver,
                _ => (CarRole?)null
            })
            .OfType<CarRole>()
            .ToHashSet();
}
