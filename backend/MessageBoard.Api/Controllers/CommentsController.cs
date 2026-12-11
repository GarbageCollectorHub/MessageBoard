using MessageBoard.Api.Comments;
using MessageBoard.Application.Comments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Domain.Constants;
using Microsoft.AspNetCore.Mvc;

namespace MessageBoard.Api.Controllers;

[ApiController]
[Route("api/comments")]
public sealed class CommentsController(CommentService commentService) : ControllerBase
{
    // Дополнительный 1 МБ сверх лимита изображения для полей и заголовков multipart-формы.
    private const int MaxCreateRequestBytes = AttachmentLimits.ImageMaxSizeBytes + 1024 * 1024;

    // Ограничиваем количество полей формы, чтобы снизить риск злоупотреблений.
    private const int MaxFormSections = 16;



    [HttpGet]
    [EndpointDescription("Returns up to 25 root comments per page. By default, returns page 1 with the newest comments first.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    public async Task<ActionResult<CommentPageResponseDto>> Get([FromQuery] GetCommentsRequestDto request, CancellationToken ct)
    {
        CommentPageResponseDto response = await commentService.GetRootPageAsync(request, ct);

        return Ok(response);
    }


    [HttpGet("{parentId}/replies")]
    [EndpointDescription("Returns up to 10 direct replies, oldest first. Pass nextCursor as cursor to load more.")]
    [ProducesResponseType(StatusCodes.Status200OK)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)] // parentId not found
    public async Task<ActionResult<CommentRepliesResponseDto>> GetReplies([FromRoute] long parentId, [FromQuery] string? cursor, CancellationToken ct)
    {
        CommentRepliesResponseDto response = await commentService.GetRepliesAsync(parentId, cursor, ct);

        return Ok(response);
    }


    [HttpPost]
    [Consumes("multipart/form-data")]
    [RequestSizeLimit(MaxCreateRequestBytes)]
    [RequestFormLimits(ValueCountLimit = MaxFormSections)]
    [EndpointDescription(
        "Creates a comment or reply with an optional attachment. " +
        "Supported formats: JPG, JPEG, PNG, GIF (up to 10 MB) or TXT (up to 100 KB).")]
    [ProducesResponseType(StatusCodes.Status201Created)]
    [ProducesResponseType<ValidationProblemDetails>(StatusCodes.Status400BadRequest)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status404NotFound)]   // parentId not found
    [ProducesResponseType(StatusCodes.Status413PayloadTooLarge)]
    [ProducesResponseType(StatusCodes.Status415UnsupportedMediaType)]
    public async Task<ActionResult<CommentResponseDto>> Create(
    [FromForm] CreateCommentFormDto request,
    CancellationToken ct)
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