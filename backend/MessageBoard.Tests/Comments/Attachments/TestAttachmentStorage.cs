using MessageBoard.Application.Comments.Attachments;

namespace MessageBoard.Tests.Comments.Attachments;


// Заменяет Blob Storage в тестах. Хранит файлы в памяти и позволяет
// проверить их сохранение и чтение без подключения к Azure или Azurite.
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


    public Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct)
    {
        // Если сервис передаст ключ, под которым файл не сохранялся,
        // Single() выбросит исключение и тест завершится с ошибкой.
        var file = Uploads.Single(item => item.Key == storageKey);

        // MemoryStream позволяет читать сохранённые байты через Stream,
        // имитируя получение файла из storage.
        return Task.FromResult<Stream>(
            new MemoryStream(file.Content, writable: false));   // false - только чтение
    }
}