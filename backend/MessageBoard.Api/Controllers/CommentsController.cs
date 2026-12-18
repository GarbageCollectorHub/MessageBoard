using MessageBoard.Api.Comments;
using MessageBoard.Api.Configuration;
using MessageBoard.Application.Comments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Domain.Constants;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.RateLimiting;
using System.Net.Mime;

namespace MessageBoard.Api.Controllers;

[ApiController]
[Route("api/comments")]
[ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
[ProducesResponseType<ProblemDetails>(StatusCodes.Status500InternalServerError)]
public sealed class CommentsController(CommentService commentService) : ControllerBase
{
    // Дополнительный 1 МБ сверх лимита изображения для полей и заголовков multipart-формы.
    private const int MaxCreateRequestBytes = AttachmentLimits.ImageMaxSizeBytes + 1024 * 1024;

    // Ограничиваем количество секций multipart-формы, включая текстовые поля и файлы.
    private const int MaxFormSections = 16;


    [HttpGet]
    [EndpointDescription("Returns up to 25 root comments per page. By default, returns page 1 with the newest comments first.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    public async Task<ActionResult<CommentPageResponseDto>> Get(
        [FromQuery] GetCommentsRequestDto request, CancellationToken ct)
    {
        CommentPageResponseDto response = await commentService.GetRootPageAsync(request, ct);

        return Ok(response);
    }


    [HttpGet("{parentId}/replies")]
    [EndpointDescription("Returns up to 10 direct replies, oldest first. Pass nextCursor as cursor to load more.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<ActionResult<CommentRepliesResponseDto>> GetReplies(
        [FromRoute] long parentId, [FromQuery] string? cursor, CancellationToken ct)
    {
        CommentRepliesResponseDto response = await commentService.GetRepliesAsync(parentId, cursor, ct);

        return Ok(response);
    }


    [HttpGet("{commentId}/attachment")]
    [EndpointDescription("Returns the file attached to a comment or reply.")]
    [ProducesResponseType(
        typeof(Stream),
        StatusCodes.Status200OK,
        MediaTypeNames.Image.Jpeg,
        MediaTypeNames.Image.Png,
        MediaTypeNames.Image.Gif,
        MediaTypeNames.Text.Plain)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    public async Task<IActionResult> GetAttachment([FromRoute] long commentId, CancellationToken ct)
    {
        CommentAttachmentDownload? file = await commentService.GetAttachmentAsync(commentId, ct);

        if (file is null)
        {
            return Problem(
                statusCode: StatusCodes.Status404NotFound,
                title: "Attachment not found.");
        }

        // Запрещаем браузеру определять MIME-тип по содержимому файла.
        // Например, TXT с HTML-разметкой должен обрабатываться как обычный текст.
        Response.Headers.XContentTypeOptions = "nosniff";

        // После сохранения содержимое файла не изменяется, поэтому разрешаем браузеру кешировать его.
        // private запрещает хранить ответ в общих кешах, например на прокси-серверах.
        Response.Headers.CacheControl = "private, max-age=300";

        // Для TXT передаём имя в File(), чтобы браузер предложил скачать файл.
        // Для изображений передаём null, чтобы они отображались прямо в браузере.
        string? downloadFileName = file.ContentType == MediaTypeNames.Text.Plain
            ? file.FileName
            : null;

        // ASP.NET Core автоматически освобождает поток Stream после завершения передачи файла клиенту.
        return File(file.Content, file.ContentType, downloadFileName);
    }


    [HttpPost]
    [EnableRateLimiting(RateLimitingConfiguration.CreateCommentPolicy)]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxCreateRequestBytes)]
    [RequestFormLimits(ValueCountLimit = MaxFormSections)]
    [EndpointDescription(
        "Creates a comment or reply with an optional attachment. " +
        "Supported formats: JPG, JPEG, PNG, GIF (up to 10 MB) or TXT (up to 100 KB).")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status429TooManyRequests)]
    public async Task<ActionResult<CommentResponseDto>> Create(
        [FromForm] CreateCommentFormDto request, CancellationToken ct)
    {
        // Model binding не учитывает файлы из других полей формы.
        // Проверяем всю коллекцию, чтобы нельзя было обойти ограничение на один файл.
        IFormFileCollection files = Request.Form.Files;

        if (files.Count > 1)
        {
            ModelState.AddModelError(nameof(request.Attachment), "Only one attachment is allowed.");

            return ValidationProblem(ModelState);
        }

        // Единственный файл должен быть передан через поле Attachment,
        // иначе model binding не привяжет его к request.Attachment.
        if (files.Count == 1 &&
            !string.Equals(files[0].Name, nameof(request.Attachment), StringComparison.OrdinalIgnoreCase))
        {
            ModelState.AddModelError(nameof(request.Attachment), "Use the Attachment field to upload a file.");

            return ValidationProblem(ModelState);
        }

        IFormFile? file = request.Attachment;
        await using Stream? stream = file?.OpenReadStream();

        CommentAttachmentUpload? upload = file is not null && stream is not null
            ? new(file.FileName, file.Length, stream)
            : null;

        CommentResponseDto response = await commentService.CreateAsync(request, upload, ct);

        return StatusCode(StatusCodes.Status201Created, response);
    }

}