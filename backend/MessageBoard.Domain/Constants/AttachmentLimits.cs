namespace MessageBoard.Domain.Constants;




/// <summary>
/// Задаёт максимальный размер файла при загрузке
/// и максимальную ширину и высоту изображения после обработки.
/// </summary>

public static class AttachmentLimits
{
    // Максимальная длина имени файла вместе с расширением.
    public const int MaxFileNameLength = 255;


    // В расчётах один КБ равен 1024 байтам, а один МБ — 1024 КБ.
    private const int BytesInKb = 1024;
    private const int BytesInMb = 1024 * BytesInKb; 


    // КБ и МБ показываем в сообщениях об ошибках. С размером файла сравниваем предел в байтах.
    public const int TextMaxSizeKb = 100;   // Лимит TXT до декодирования.
    public const int TextMaxSizeBytes = TextMaxSizeKb * BytesInKb;


    public const int ImageMaxSizeMb = 10;   // Лимит изображения до обработки.
    public const int ImageMaxSizeBytes = ImageMaxSizeMb * BytesInMb;


    // Границы готового изображения в пикселях после пропорционального уменьшения.
    public const uint ImageMaxOutputWidth = 320;
    public const uint ImageMaxOutputHeight = 240;

}