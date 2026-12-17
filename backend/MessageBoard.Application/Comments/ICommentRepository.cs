using MessageBoard.Application.Comments.DTOs;
using MessageBoard.Application.Comments.Queries;
using MessageBoard.Domain.Entities;

namespace MessageBoard.Application.Comments;

public interface ICommentRepository
{
    void Add(Comment comment);

    Task<bool> ExistsByIdAsync(long id, CancellationToken ct = default);

    /// <summary>
    ///     Возвращает метаданные прикреплённого файла по ID комментария или <see langword="null"/>, если файл отсутствует.
    /// </summary>
    Task<CommentAttachment?> GetAttachmentAsync(long commentId, CancellationToken ct = default);

    Task<int> SaveChangesAsync(CancellationToken ct = default);

    /// <summary>
    ///     Возвращает страницу корневых комментариев с учётом выбранной сортировки.
    ///     Вложенные ответы загружаются отдельно через <see cref="GetRepliesAsync"/>.
    /// </summary>
    Task<CommentPageResponseDto> GetRootPageAsync(GetCommentsRequestDto request, CancellationToken ct = default);


    /// <summary>
    ///     Возвращает до <paramref name="limit"/> прямых ответов на указанный комментарий.
    ///     Если <paramref name="cursor"/> равен <see langword="null"/>, выборка начинается с первого ответа.
    /// </summary>
    Task<IReadOnlyList<CommentResponseDto>> GetRepliesAsync(
        long parentId, CommentReplyCursor? cursor, int limit, CancellationToken ct = default);

}