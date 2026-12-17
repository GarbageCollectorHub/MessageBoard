using Azure;
using Azure.Storage.Blobs;
using Azure.Storage.Blobs.Models;
using MessageBoard.Application.Comments.Attachments;
using Microsoft.Extensions.Configuration;


namespace MessageBoard.Infrastructure.Attachments;


public sealed class BlobCommentAttachmentStorage(IConfiguration configuration) : ICommentAttachmentStorage
{
    private const string ContainerName = "comment-attachments";

    // Lazy создаёт BlobContainerClient при первом обращении к Value
    // и сохраняет экземпляр для повторного использования.
    private readonly Lazy<BlobContainerClient> _container =
        new(() => CreateClient(configuration));


    public async Task UploadAsync(
            string storageKey,
            byte[] content,
            string contentType,
            CancellationToken ct
        )
    {
        // Получаем объект для работы с контейнером Blob Storage.
        BlobContainerClient containerClient = _container.Value;

        // Получаем объект для загрузки файла по указанному ключу в контейнере.
        BlobClient blobClient = containerClient.GetBlobClient(storageKey);

        // Преобразуем byte[] в BinaryData — тип, который ожидает Azure SDK при загрузке файла.
        BinaryData data = BinaryData.FromBytes(content);

        // Сохраняем MIME-тип файла, определённый в Application после валидации,
        // чтобы Blob Storage возвращал корректный Content-Type.
        BlobUploadOptions options = new()
        {
            HttpHeaders = new BlobHttpHeaders
            {
                ContentType = contentType
            }
        };


        try
        {
            await blobClient.UploadAsync(data, options, ct);
        }
        catch (RequestFailedException error)
            when (error.ErrorCode == BlobErrorCode.ContainerNotFound.ToString())
        {
            // Если контейнер отсутствует, создаём его с запретом анонимного доступа и повторяем загрузку.
            // Так избегаем лишней проверки его наличия перед каждой загрузкой.
            await containerClient.CreateIfNotExistsAsync(PublicAccessType.None, cancellationToken: ct);

            await blobClient.UploadAsync(data, options, ct);

        }

    }


    public async Task<Stream> OpenReadAsync(string storageKey, CancellationToken ct)
    {
        BlobClient blob = _container.Value.GetBlobClient(storageKey);

        // DownloadStreamingAsync возвращает поток (Stream) для чтения файла из Blob Storage
        // без предварительной загрузки всего содержимого файла в массив байтов (byte[]).
        var result = await blob.DownloadStreamingAsync(cancellationToken: ct);

        // Возвращает открытый поток (Stream). Использование using здесь закроет поток до того, как получатель начнёт его читать.
        return result.Value.Content;
    }


    private static BlobContainerClient CreateClient(
        IConfiguration configuration)
    {
        string? connectionString = configuration.GetConnectionString("Attachments");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("ConnectionStrings:Attachments is not configured.");
        }

        // Используем версию Blob API, которую поддерживает Azurite 3.35.
        BlobClientOptions options = new (BlobClientOptions.ServiceVersion.V2025_11_05);

        return new BlobContainerClient(connectionString, ContainerName, options);
    }

}