


namespace MessageBoard.Application.Comments.Attachments;

public interface ICommentAttachmentStorage
{
    Task UploadAsync(
            string storageKey,
            byte[] content,
            string contentType,
            CancellationToken ct
        );


    /// <summary>
    ///     Открывает поток (Stream) для чтения файла из storage по указанному ключу.
    ///     За освобождение потока отвечает получатель.
    ///
    ///     В ASP.NET Core при возврате файла через File() поток освобождается автоматически
    /// </summary>
    Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct);

}