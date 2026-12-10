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

/// <param name="FileName">Исходное имя файла.</param>
/// <param name="Length">Размер файла в байтах.</param>
/// <param name="Content">Stream для чтения содержимого загруженного файла.</param>

public sealed record CommentAttachmentUpload(
    string FileName, long Length, Stream Content);

