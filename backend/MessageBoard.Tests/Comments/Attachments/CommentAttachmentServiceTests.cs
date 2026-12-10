using FluentValidation;
using ImageMagick;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Domain.Constants;
using MessageBoard.Domain.Entities;
using MessageBoard.Infrastructure.Attachments;

namespace MessageBoard.Tests.Comments.Attachments;

public sealed class CommentAttachmentServiceTests
{

    // Проверяем поддержку расширения .jpeg и загрузку уменьшенного изображения.
    // В метаданных должны остаться имя без пути и размер сохранённого файла.
    [Fact]
    public async Task SaveAsync_Jpeg_UploadsResizedImage()
    {
        TestStorage storage = new();

        CommentAttachmentService service =
            new(new ImageAttachmentProcessor(), storage);

        // Создаём изображение вдвое больше допустимого размера,
        // чтобы проверить результат уменьшения перед загрузкой.
        using MagickImage image = new(MagickColors.Red, 640, 480);

        using MemoryStream stream =
            new(image.ToByteArray(MagickFormat.Jpeg));

        CommentAttachmentUpload upload = new(
            @"C:\fakepath\photo.jpeg",
            stream.Length,
            stream);

        CommentAttachment result =
            await service.SaveAsync(upload, CancellationToken.None);

        var saved = Assert.Single(storage.Uploads);

        Assert.Equal("photo.jpeg", result.FileName);
        Assert.Equal(result.StorageKey, saved.Key);
        Assert.Equal("image/jpeg", saved.ContentType);
        Assert.Equal(saved.ContentType, result.ContentType);
        Assert.Equal(saved.Content.LongLength, result.SizeBytes);

        // Открываем изображение из байтов, переданных в хранилище,
        // чтобы проверить размеры фактически загруженного файла.
        using MagickImage output = new(saved.Content);

        Assert.Equal(320u, output.Width);
        Assert.Equal(240u, output.Height);
    }


    // После проверки TXT пользователь должен получить при скачивании
    // исходный файл с той же кодировкой и меткой BOM.
    [Fact]
    public async Task SaveAsync_Utf16Text_KeepsOriginalBytes()
    {
        TestStorage storage = new();

        CommentAttachmentService service =
            new(new ImageAttachmentProcessor(), storage);

        // FF FE — метка UTF-16 LE, 41 00 — заглавная латинская буква A.
        byte[] bytes = [0xFF, 0xFE, 0x41, 0x00];

        using MemoryStream stream = new(bytes);

        CommentAttachmentUpload upload =
            new("note.txt", stream.Length, stream);

        await service.SaveAsync(upload, CancellationToken.None);

        var saved = Assert.Single(storage.Uploads);

        Assert.Equal("text/plain", saved.ContentType);
        Assert.Equal(bytes, saved.Content);
    }


    // Пустые файлы, неподдерживаемые расширения и превышение лимита
    // должны обнаруживаться до загрузки файла в хранилище.
    [Theory]
    [InlineData("note.txt", AttachmentLimits.TextMaxSizeBytes + 1)]
    [InlineData("photo.jpg", AttachmentLimits.ImageMaxSizeBytes + 1)]
    [InlineData("empty.txt", 0)]
    [InlineData("app.exe", 1)]
    public async Task SaveAsync_InvalidFile_RejectsBeforeUpload(
        string name,
        int length)
    {
        TestStorage storage = new();

        CommentAttachmentService service =
            new(new ImageAttachmentProcessor(), storage);

        // Для проверки расширения и размера достаточно метаданных файла.
        // Stream.Null позволяет не создавать массив размером в несколько мегабайт.
        CommentAttachmentUpload upload =
            new(name, length, Stream.Null);

        ValidationException error =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.SaveAsync(upload, CancellationToken.None));

        Assert.Contains(
            error.Errors,
            failure => failure.PropertyName == "Attachment");

        Assert.Empty(storage.Uploads);
    }


    // Имя файла должно помещаться в столбец FileName.
    // Отклоняем слишком длинное имя до сохранения файла в Blob Storage.
    [Fact]
    public async Task SaveAsync_FileNameTooLong_RejectsBeforeUpload()
    {
        TestStorage storage = new();

        CommentAttachmentService service =
            new(new ImageAttachmentProcessor(), storage);

        string extension = ".txt";

        string fileName =
            new string('a', AttachmentLimits.MaxFileNameLength - extension.Length + 1)
            + extension;

        CommentAttachmentUpload upload =
            new(fileName, 1, Stream.Null);

        ValidationException error =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.SaveAsync(upload, CancellationToken.None));

        Assert.Contains(
            error.Errors,
            failure => failure.PropertyName == "Attachment");

        Assert.Empty(storage.Uploads);
    }


    // Расширение .png само по себе не гарантирует, что файл является изображением.
    // Если проверка содержимого завершилась ошибкой, файл не должен попасть в хранилище.
    [Fact]
    public async Task SaveAsync_InvalidImage_DoesNotUploadFile()
    {
        TestStorage storage = new();

        CommentAttachmentService service =
            new(new ImageAttachmentProcessor(), storage);

        byte[] bytes = [0x01, 0x02, 0x03, 0x04];

        using MemoryStream stream = new(bytes);

        CommentAttachmentUpload upload =
            new("photo.png", stream.Length, stream);

        ValidationException error =
            await Assert.ThrowsAsync<ValidationException>(
                () => service.SaveAsync(upload, CancellationToken.None));

        Assert.Contains(
            error.Errors,
            failure => failure.PropertyName == "Attachment");

        Assert.Empty(storage.Uploads);
    }


    // Заменяет Blob Storage в тестах. Сохраняет переданные данные в памяти,
    // чтобы проверить содержимое файла, его ключ и MIME-тип без подключения к Azure.
    private sealed class TestStorage : ICommentAttachmentStorage
    {
        public List<(string Key, byte[] Content, string ContentType)> Uploads
        { get; } = [];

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

}