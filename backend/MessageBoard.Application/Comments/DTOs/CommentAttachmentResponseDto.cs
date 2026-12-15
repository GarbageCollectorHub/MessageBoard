

namespace MessageBoard.Application.Comments.DTOs;


public sealed record CommentAttachmentResponseDto
{
    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public required long SizeBytes { get; init; }
}