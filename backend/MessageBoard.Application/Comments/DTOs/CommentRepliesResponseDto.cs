namespace MessageBoard.Application.Comments.DTOs;



public sealed record CommentRepliesResponseDto
{
    public required IReadOnlyList<CommentResponseDto> Items { get; init; }

    // Порядок Id не всегда совпадает с порядком создания ответов.
    // Поэтому сортируем по времени создания, а при его совпадении — по Id.
    // В курсоре через точку записаны время создания последнего ответа в UtcTicks и его Id (например, "638712864000000000.42").
    // Если следующих ответов нет, возвращаем null.
    public string? NextCursor { get; init; }

}