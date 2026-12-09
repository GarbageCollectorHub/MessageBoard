namespace MessageBoard.Application.Comments.Attachments.Models;


/// <summary>
/// 
///     IFormFile — HTTP-специфичный интерфейс ASP.NET Core.
///     Чтобы Application оставался независимым от ASP.NET Core, передаём только необходимые данные.
///
///     Stream используем вместо byte[], чтобы сначала проверить размер файла
///     и только после этого выделить память под массив и прочитать содержимое.
///     
/// </summary>

public sealed record CommentAttachmentUpload(
    string FileName, long Length, Stream Content);

