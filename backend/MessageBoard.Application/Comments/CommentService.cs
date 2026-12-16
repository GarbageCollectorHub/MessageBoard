using FluentValidation;
using FluentValidation.Results;
using MessageBoard.Application.Captcha;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Application.Comments.Exceptions;
using MessageBoard.Application.Comments.Queries;
using MessageBoard.Domain.Entities;
using Microsoft.Extensions.Logging;
using System.Diagnostics;
using System.Globalization;

namespace MessageBoard.Application.Comments;

public sealed class CommentService(
                ICommentRepository commentRepository, 
                IValidator<CreateCommentRequestDto> validator,
                IValidator<GetCommentsRequestDto> getCommentsValidator,
                CaptchaService captchaService,
                CommentAttachmentService attachmentService,
                ILogger<CommentService> logger
                )
{

    private const int ReplyBatchSize = 10;

    public async Task<CommentPageResponseDto> GetRootPageAsync(GetCommentsRequestDto request, CancellationToken ct = default)
    {
        ArgumentNullException.ThrowIfNull(request);

        await getCommentsValidator.ValidateAndThrowAsync(request, ct);

        return await commentRepository.GetRootPageAsync(request, ct);
    }


    //public async Task<CommentRepliesResponseDto> GetRepliesAsync(long parentId, string? cursor,
    //    CancellationToken ct = default)
    //{
    //    if (parentId <= 0)
    //    {
    //        throw new ValidationException(new[]
    //        {
    //            new ValidationFailure(nameof(parentId), "Parent ID must be greater than zero.")
    //        });
    //    }

    //    CommentReplyCursor? replyCursor = ParseReplyCursor(cursor);

    //    if (!await commentRepository.ExistsByIdAsync(parentId, ct))
    //    {
    //        throw new ParentCommentNotFoundException(parentId);
    //    }

    //    // Запрашиваем 11 ответов: дополнительный нужен, чтобы определить наличие следующей порции
    //    IReadOnlyList<CommentResponseDto> replies = await commentRepository.GetRepliesAsync(
    //        parentId, replyCursor, ReplyBatchSize + 1, ct);

    //    if (replies.Count <= ReplyBatchSize)
    //    {
    //        return new CommentRepliesResponseDto(replies, null);
    //    }

    //    CommentResponseDto[] items = replies.Take(ReplyBatchSize).ToArray();
    //    CommentResponseDto lastReply = items[ReplyBatchSize - 1];

    //    // Курсор указывает на 10-й ответ, чтобы следующий запрос начался с 11-го
    //    string nextCursor = string.Create(
    //        CultureInfo.InvariantCulture, $"{lastReply.CreatedAtUtc.UtcTicks}.{lastReply.Id}");

    //    return new CommentRepliesResponseDto(items, nextCursor);
    //}
    public async Task<CommentRepliesResponseDto> GetRepliesAsync(
        long parentId, string? cursor, CancellationToken ct = default)
    {
        if (parentId <= 0)
        {
            throw new ValidationException(new[]
            {
            new ValidationFailure(nameof(parentId), "Parent ID must be greater than zero.")
        });
        }

        CommentReplyCursor? replyCursor = ParseReplyCursor(cursor);

        if (!await commentRepository.ExistsByIdAsync(parentId, ct))
        {
            throw new ParentCommentNotFoundException(parentId);
        }

        // Запрашиваем один дополнительный ответ, чтобы узнать, есть ли следующая порция, без отдельного запроса к БД.
        IReadOnlyList<CommentResponseDto> replies = await commentRepository.GetRepliesAsync(
            parentId, replyCursor, ReplyBatchSize + 1, ct);

        // Если все ответы поместились в одну порцию, следующий курсор не нужен.
        if (replies.Count <= ReplyBatchSize)
        {
            return new CommentRepliesResponseDto
            {
                Items = replies
            };
        }

        // Дополнительный ответ пока не отдаём клиенту — с него начнётся следующая порция.
        CommentResponseDto[] items = replies.Take(ReplyBatchSize).ToArray();
        CommentResponseDto lastReply = items[ReplyBatchSize - 1];

        // Курсор формируем по последнему возвращаемому ответу в формате "UtcTicks.Id".
        string nextCursor = string.Create(CultureInfo.InvariantCulture, $"{lastReply.CreatedAtUtc.UtcTicks}.{lastReply.Id}");

        return new CommentRepliesResponseDto
        {
            Items = items,
            NextCursor = nextCursor
        };
    }


    public async Task<CommentResponseDto> CreateAsync(
        CreateCommentRequestDto request,
        CommentAttachmentUpload? upload = null,
        CancellationToken ct = default
        )
    {
        ArgumentNullException.ThrowIfNull(request);

        await validator.ValidateAndThrowAsync(request, ct);

        // Проверяем CAPTCHA до обращения к БД и обработки вложения.
        // Запросы с неверным кодом не должны запускать обработку изображений.
        if (!captchaService.VerifyCaptcha(request.CaptchaId, request.CaptchaText!))
        {
            throw new ValidationException(new[]
            {
                new ValidationFailure(nameof(request.CaptchaText), "CAPTCHA is invalid. Get a new image and try again.")
            });
        }


        // Проверяем существование родителя до загрузки файла,
        // чтобы не сохранять вложение для несуществующего комментария.
        if (request.ParentId is long parentId &&
            !await commentRepository.ExistsByIdAsync(parentId, ct))
        {
            throw new ParentCommentNotFoundException(parentId);
        }

        var comment = new Comment
        {
            UserName = request.UserName!,
            Email = request.Email!,
            HomePage = request.HomePage,
            Text = request.Text!,
            ParentId = request.ParentId,
            CreatedAtUtc = DateTimeOffset.UtcNow
        };

        if (upload is not null)
        {
            // SaveAsync сохраняет файл в storage и возвращает метаданные для записи в БД.
            // EF Core сохранит их вместе с комментарием и заполнит CommentId.
            comment.Attachment = await attachmentService.SaveAsync(upload, ct);
        }

        try
        {
            commentRepository.Add(comment);

            await commentRepository.SaveChangesAsync(ct);
        }
        catch (Exception) when (comment.Attachment is { } attachment)
        {
            // Файл уже сохранён в storage. Если связь с БД оборвалась во время SaveChangesAsync,
            // по StorageKey из лога можно проверить, успела ли БД сохранить запись о файле в CommentAttachments.
            logger.LogWarning(
                "Uploaded attachment may have no matching database record. " +
                "StorageKey: {StorageKey}. TraceId: {TraceId}",
                attachment.StorageKey,
                Activity.Current?.Id);

            throw;
        }


        CommentAttachmentResponseDto? attachmentDto = null;

        if (comment.Attachment is not null)
        {
            attachmentDto = new CommentAttachmentResponseDto
            {
                FileName = comment.Attachment.FileName,
                ContentType = comment.Attachment.ContentType,
                SizeBytes = comment.Attachment.SizeBytes
            };
        }


        return new CommentResponseDto
        {
            Id = comment.Id,
            UserName = comment.UserName,
            HomePage = comment.HomePage,
            Text = comment.Text,
            ParentId = comment.ParentId,
            CreatedAtUtc = comment.CreatedAtUtc,
            Attachment = attachmentDto
        };

    }


    private static CommentReplyCursor? ParseReplyCursor(string? cursor)
    {
        // Без курсора загружаем первые ответы в ветке.
        if (string.IsNullOrWhiteSpace(cursor))
        {
            return null;
        }

        // Клиент передаёт nextCursor из предыдущего ответа API. Например: "?cursor=638712864000000000.42"
        // До точки — дата последнего показанного комментария, после точки — его Id (42)
        string[] parts = cursor.Split('.', 2);

        if (parts.Length == 2
            && long.TryParse(parts[0], NumberStyles.None, CultureInfo.InvariantCulture, out long utcTicks)
            && long.TryParse(parts[1], NumberStyles.None, CultureInfo.InvariantCulture, out long id)
            && utcTicks <= DateTimeOffset.MaxValue.UtcTicks
            && id > 0)
        {
            // Восстанавливаем дату и Id, по которым репозиторий найдёт следующие ответы.
            return new CommentReplyCursor(new DateTimeOffset(utcTicks, TimeSpan.Zero), id);
        }

        throw new ValidationException(new[]
        {
            new ValidationFailure(nameof(cursor), "Use the nextCursor value from the previous response.")
        });
    }


}
