using MessageBoard.Application.Comments.Attachments.Models;

namespace MessageBoard.Application.Comments.Attachments;




public interface IImageAttachmentProcessor
{
    /// <summary>
    /// Проверяет исходное изображение, уменьшает его при необходимости
    /// и возвращает обработанные байты и тип содержимого, например image/png.
    /// </summary>

    /// <exception cref="FluentValidation.ValidationException">
    /// Файл отклонён при проверке. Ключ ошибки — <c>Attachment</c>.
    /// </exception>

    ProcessedImageAttachment Process(string fileName, byte[] fileBytes);
}