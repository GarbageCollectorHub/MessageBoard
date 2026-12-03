namespace MessageBoard.Domain.Entities;



public sealed class CommentAttachment
{
    public long CommentId { get; private set; }

    public required string StorageKey { get; init; }

    public required string FileName { get; init; }

    public required string ContentType { get; init; }

    public required long SizeBytes { get; init; }

}