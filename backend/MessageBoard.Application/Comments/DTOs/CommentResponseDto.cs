namespace MessageBoard.Application.Comments.DTOs;



public sealed record CommentResponseDto
{
    public required long Id { get; init; }
    public required string UserName { get; init; }
    public string? HomePage { get; init; }
    public required string Text { get; init; }
    public long? ParentId { get; init; }
    public required DateTimeOffset CreatedAtUtc { get; init; }

    public int ReplyCount { get; init; }
    public CommentAttachmentResponseDto? Attachment { get; init; }

}