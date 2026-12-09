


namespace MessageBoard.Application.Comments.Attachments;

public interface ICommentAttachmentStorage
{
    Task UploadAsync(
            string storageKey,
            byte[] content,
            string contentType,
            CancellationToken ct
        );


}