using System.Security.Claims;
using Microsoft.AspNetCore.Http.Features;
using Microsoft.AspNetCore.WebUtilities;
using Microsoft.Net.Http.Headers;
using SchoolCRM.Api.Authentication;
using SchoolCRM.Application.Tickets;
using SchoolCRM.Domain.Tickets;

namespace SchoolCRM.Api.Tickets;

public static partial class TicketEndpoints
{
    public const long AttachmentRequestLimit = TicketAttachment.MaxFileSize + 64 * 1024;
    private static void MapTicketAttachmentEndpoints(this IEndpointRouteBuilder endpoints)
    {
        var group = endpoints.MapGroup("/api/tickets/{id}/attachments").WithTags("Tickets").RequireAuthorization(AuthorizationPolicies.TicketReader);
        group.MapGet("/", async (string id, ClaimsPrincipal user, ITicketAttachmentService attachments, CancellationToken token) =>
        {
            if (!ValidId(id, out var key)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var items = await attachments.ListAsync(key, userId, user.IsInRole(AuthorizationPolicies.Admin), token);
            return items is null ? MissingTicket() : Results.Ok(items);
        }).WithSummary("Метаданные вложений разрешённой заявки: CreatedAt DESC, Id DESC")
            .Produces<IReadOnlyList<TicketAttachmentResponse>>().ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
        group.MapPost("/", UploadAttachment)
            .AddEndpointFilter(async (context, next) =>
            {
                // Require the existing CSRF header before antiforgery could fall back to form buffering.
                if (string.IsNullOrEmpty(context.HttpContext.Request.Headers["X-CSRF-TOKEN"]))
                    return Results.Problem(statusCode: 400, title: "Недействительный CSRF-токен. Обновите токен и повторите запрос.");
                var feature = context.HttpContext.Features.Get<IHttpMaxRequestBodySizeFeature>();
                if (feature is { IsReadOnly: false }) feature.MaxRequestBodySize = AttachmentRequestLimit;
                return await next(context);
            }).AddEndpointFilter<CsrfValidationFilter>()
            .Accepts<TicketAttachmentUploadForm>("multipart/form-data")
            .WithSummary("Загрузить один JPEG/PNG: multipart поле file, до 10 МиБ, до пяти на заявку")
            .Produces<TicketAttachmentResponse>(201).ProducesProblem(400).ProducesProblem(401).ProducesProblem(403)
            .ProducesProblem(404).ProducesProblem(409).ProducesProblem(413).ProducesProblem(415);
        group.MapGet("/{attachmentId}/download", async (string id, string attachmentId, ClaimsPrincipal user, ITicketAttachmentService attachments, HttpContext context, CancellationToken token) =>
        {
            if (!ValidId(id, out var key) || !ValidId(attachmentId, out var attachmentKey)) return InvalidId();
            if (!UserId(user, out var userId)) return Results.Unauthorized();
            var file = await attachments.DownloadAsync(key, attachmentKey, userId, user.IsInRole(AuthorizationPolicies.Admin), token);
            if (file is null) return MissingTicket();
            context.Response.Headers.XContentTypeOptions = "nosniff";
            context.Response.Headers.CacheControl = "no-store";
            // Framework builds and encodes Content-Disposition, including filename* for Cyrillic.
            return Results.File(file.Content, "application/octet-stream", file.OriginalFileName, enableRangeProcessing: false);
        }).WithSummary("Защищённое скачивание после проверки родительской заявки")
            .Produces(200, contentType: "application/octet-stream").ProducesValidationProblem().ProducesProblem(401).ProducesProblem(403).ProducesProblem(404);
    }

    private static async Task<IResult> UploadAttachment(string id, ClaimsPrincipal user, ITicketAttachmentService attachments, HttpRequest request, CancellationToken token)
    {
        if (!ValidId(id, out var key)) return InvalidId();
        if (!UserId(user, out var userId)) return Results.Unauthorized();
        var admin = user.IsInRole(AuthorizationPolicies.Admin);
        if (!await attachments.CanAccessAsync(key, userId, admin, token)) return MissingTicket();
        if (request.ContentLength > AttachmentRequestLimit) return AttachmentFailure(AttachmentError.TooLarge);
        if (!MediaTypeHeaderValue.TryParse(request.ContentType, out var media) || !media.MediaType.Equals("multipart/form-data", StringComparison.OrdinalIgnoreCase))
            return AttachmentFailure(AttachmentError.UnsupportedType);
        var boundary = HeaderUtilities.RemoveQuotes(media.Boundary).Value;
        if (string.IsNullOrWhiteSpace(boundary) || boundary.Length > 128) return AttachmentFailure(AttachmentError.Validation);
        try
        {
            var reader = new MultipartReader(boundary, request.Body) { BodyLengthLimit = AttachmentRequestLimit, HeadersCountLimit = 8, HeadersLengthLimit = 4096 };
            var section = await reader.ReadNextSectionAsync(token);
            if (section is null || !ContentDispositionHeaderValue.TryParse(section.ContentDisposition, out var disposition) ||
                !disposition.DispositionType.Equals("form-data", StringComparison.OrdinalIgnoreCase) ||
                HeaderUtilities.RemoveQuotes(disposition.Name).Value != "file" || (!disposition.FileName.HasValue && !disposition.FileNameStar.HasValue))
                return AttachmentFailure(AttachmentError.Validation);
            var fileName = HeaderUtilities.RemoveQuotes(disposition.FileNameStar.HasValue ? disposition.FileNameStar : disposition.FileName).Value!;
            if (!TicketAttachment.ValidFileName(fileName)) return AttachmentFailure(AttachmentError.Validation);
            var expectedType = TicketAttachment.AllowedContentType(fileName);
            if (expectedType is null || section.ContentType != expectedType) return AttachmentFailure(AttachmentError.UnsupportedType);
            var content = await TicketAttachmentUpload.ReadAsync(section.Body, token);
            if (content is null) return AttachmentFailure(AttachmentError.TooLarge);
            // Reject additional form fields/files before persisting anything: no mass assignment or partial request success.
            if (await reader.ReadNextSectionAsync(token) is not null) return AttachmentFailure(AttachmentError.Validation);
            var result = await attachments.UploadAsync(key, userId, admin, fileName, expectedType, content, token);
            return result.Error is { } error ? AttachmentFailure(error) : Results.Json(result.Value, statusCode: 201);
        }
        catch (BadHttpRequestException exception) when (exception.StatusCode == 413) { return AttachmentFailure(AttachmentError.TooLarge); }
        catch (InvalidDataException) { return AttachmentFailure(AttachmentError.Validation); }
        catch (IOException) when (!token.IsCancellationRequested) { return AttachmentFailure(AttachmentError.Validation); }
    }

    private static IResult AttachmentFailure(AttachmentError error) => error switch
    {
        AttachmentError.NotFound => MissingTicket(),
        AttachmentError.TooLarge => Results.Problem(statusCode: 413, title: "Размер файла не должен превышать 10 МиБ."),
        AttachmentError.UnsupportedType => Results.Problem(statusCode: 415, title: "Допустимы только корректные JPEG и PNG с соответствующим типом файла."),
        AttachmentError.Conflict => Results.Problem(statusCode: 409, title: "Данные изменились во время загрузки. Обновите список вложений."),
        AttachmentError.Limit => Results.Problem(statusCode: 409, title: "У заявки уже пять вложений. Обновите список вложений."),
        _ => Results.Problem(statusCode: 400, title: "Проверьте файл и его имя. Требуется один непустой файл в поле file.")
    };

    // OpenAPI envelope only: parsing remains streaming; no IFormFile model binding/buffering.
    private sealed record TicketAttachmentUploadForm(IFormFile File);
}
