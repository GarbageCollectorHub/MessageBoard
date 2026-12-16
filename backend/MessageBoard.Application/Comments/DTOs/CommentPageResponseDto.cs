namespace MessageBoard.Application.Comments.DTOs;

public sealed record CommentPageResponseDto
{
    public required IReadOnlyList<CommentResponseDto> Items { get; init; }

    public required int PageNumber { get; init; }
    public required int PageSize { get; init; }
    public required long TotalCount { get; init; }


    public long TotalPages
    {
        get
        {
            var pages = TotalCount / PageSize;

            if (TotalCount % PageSize > 0)
            {
                pages++;
            }

            return pages;
        }
    }

    public bool HasPreviousPage => PageNumber > 1;

    public bool HasNextPage => PageNumber < TotalPages;
}