using MessageBoard.Application.Comments.Attachments;

namespace MessageBoard.Tests.Comments.Attachments;




// Заменяет Blob Storage в тестах. Сохраняет переданные файлы в памяти,
// чтобы проверить их содержимое, размер и MIME-тип без подключения к Azure.
internal sealed class TestAttachmentStorage : ICommentAttachmentStorage
{
    public List<(string Key, byte[] Content, string ContentType)> Uploads { get; } = [];


    public Task UploadAsync(
        string storageKey,
        byte[] content,
        string contentType,
        CancellationToken ct)
    {
        Uploads.Add((storageKey, content, contentType));

        return Task.CompletedTask;
    }
}