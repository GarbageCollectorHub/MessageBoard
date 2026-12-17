namespace MessageBoard.Application.Comments.Attachments.Models;



/// <summary>
///         Содержит имя файла, MIME-тип и открытый поток для чтения содержимого.
///         Получатель должен освободить поток после завершения чтения.
/// </summary>

public sealed record CommentAttachmentDownload(
    string FileName, string ContentType, Stream Content);