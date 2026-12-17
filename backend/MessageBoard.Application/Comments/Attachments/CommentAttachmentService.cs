using FluentValidation;
using FluentValidation.Results;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Domain.Constants;
using MessageBoard.Domain.Entities;
using System.Net.Mime;


namespace MessageBoard.Application.Comments.Attachments;


public sealed class CommentAttachmentService(
        IImageAttachmentProcessor imageProcessor, ICommentAttachmentStorage storage)
{

    /// <summary>
    ///     Проверяет загруженный файл, обрабатывает изображения и сохраняет данные в storage.
    ///     Возвращает CommentAttachment с метаданными для последующего сохранения в БД.
    /// </summary>
    public async Task<CommentAttachment> SaveAsync(CommentAttachmentUpload upload, CancellationToken ct)
    {
        // Клиент может передать путь к файлу, например C:\fakepath\photo.jpg.
        // Удаляем путь с учётом разделителей Windows и Linux.
        string fileName = Path.GetFileName(upload.FileName.Replace('\\', '/')).Trim();


        // Не допускаем пустые, слишком длинные имена и управляющие символы (\n, \r, \t)
        if (fileName.Length == 0 ||
            fileName.Length > AttachmentLimits.MaxFileNameLength ||
            fileName.Any(char.IsControl))
        {
            throw CreateError($"Use a valid file name up to {AttachmentLimits.MaxFileNameLength} characters.");
        }


        // По расширению выбираем ограничение размера и способ обработки файла.
        // После чтения проверяем, соответствует ли содержимое указанному формату.
        string extension = Path.GetExtension(fileName).ToLowerInvariant();

        int maxSizeBytes = extension switch
        {
            ".txt" => AttachmentLimits.TextMaxSizeBytes,

            ".jpg" or ".jpeg" or ".png" or ".gif" => AttachmentLimits.ImageMaxSizeBytes,

            _ => throw CreateError("Use a JPG, JPEG, PNG, GIF or TXT file.")
        };


        if (upload.Length <= 0)
        {
            throw CreateError("The file is empty.");
        }

        if (upload.Length > maxSizeBytes)
        {
            string sizeLimit = extension == ".txt"
                ? $"{AttachmentLimits.TextMaxSizeKb} KB"
                : $"{AttachmentLimits.ImageMaxSizeMb} MB";

            throw CreateError($"The file must be {sizeLimit} or smaller.");
        }

        // Stream.ReadAsync может вернуть меньше байтов, чем запрошено.
        // ReadExactlyAsync продолжает чтение, а при нехватке данных выбрасывает исключение.
        byte[] content = new byte[(int)upload.Length];

        await upload.Content.ReadExactlyAsync(content, ct);

        string contentType;

        if (extension == ".txt")
        {
            // Проверяем кодировку TXT, сохраняя исходные байты, включая BOM.
            TextAttachmentValidator.Validate(fileName, content);

            contentType = MediaTypeNames.Text.Plain;
        }
        else
        {
            // Проверяем изображение, уменьшаем при необходимости и удаляем метаданные.
            // Для загрузки в storage используем обработанные байты и MIME-тип.
            (content, contentType) = imageProcessor.Process(fileName, content);
        }

        // Сохраняем файл под сгенерированным именем, не зависящим от пользовательского.
        string storageKey = Guid.NewGuid().ToString("N");

        await storage.UploadAsync(storageKey, content, contentType, ct);

        return new CommentAttachment
        {
            StorageKey = storageKey,
            FileName = fileName,
            ContentType = contentType,

            // После обработки изображения размер файла может измениться.
            // Сохраняем фактический размер данных, переданных в storage.
            SizeBytes = content.LongLength
        };
    }


    /// <summary>
    ///     Возвращает исходное имя файла, MIME-тип и открытый поток Stream для чтения содержимого.
    ///     Stream позволяет передавать файл по частям, не загружая его целиком в память сервера.
    /// </summary>
    public async Task<CommentAttachmentDownload> GetFileAsync(CommentAttachment file, CancellationToken ct)
    {
        Stream content = await storage.OpenReadAsync(file.StorageKey, ct);

        return new CommentAttachmentDownload(
            file.FileName,
            file.ContentType,
            content);
    }


    private static ValidationException CreateError(string message)
    {
        return new ValidationException([
            new ValidationFailure("Attachment", message)
        ]);
    }

}