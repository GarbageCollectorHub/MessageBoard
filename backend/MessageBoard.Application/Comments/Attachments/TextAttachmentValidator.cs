using FluentValidation;
using FluentValidation.Results;
using MessageBoard.Domain.Constants;
using System.Text;

namespace MessageBoard.Application.Comments.Attachments;

public static class TextAttachmentValidator
{
    private const string ByteOrderMark = "\uFEFF";    // U+FEFF — Unicode-символ BOM


    // Строгая декодировка: недопустимые последовательности байтов вызывают исключение вместо замены символов.
    private static readonly UTF8Encoding StrictUtf8Encoding =
        new(encoderShouldEmitUTF8Identifier: false, throwOnInvalidBytes: true);

    private static readonly UnicodeEncoding StrictUtf16LittleEndian =
        new(bigEndian: false, byteOrderMark: false, throwOnInvalidBytes: true);

    private static readonly UnicodeEncoding StrictUtf16BigEndian =
        new(bigEndian: true, byteOrderMark: false, throwOnInvalidBytes: true);


    public static void Validate(string fileName, byte[] fileBytes)
    {
        ArgumentNullException.ThrowIfNull(fileBytes);

        if (!string.Equals(Path.GetExtension(fileName), ".txt", StringComparison.OrdinalIgnoreCase))
        {
            throw CreateError("Use a .txt file.");
        }

        if (fileBytes.Length > AttachmentLimits.TextMaxSizeBytes)
        {
            throw CreateError($"The text file must be {AttachmentLimits.TextMaxSizeKb} KB or smaller.");
        }

        string text;
        try
        {
            Encoding encoding = GetTextEncoding(fileBytes);
            text = encoding.GetString(fileBytes);
        }
        catch (DecoderFallbackException)
        {
            throw CreateError("Save the file as UTF-8 or UTF-16 with a BOM.");
        }

        // GetString включает метку BOM в строку. Если кроме неё ничего нет, файл пустой
        if (text.Length == 0 || text == ByteOrderMark)
        {
            throw CreateError("The file is empty.");
        }

        // Управляющие символы (например, \0) помогают выявить бинарные файлы даже в корректном UTF-8
        // Разрешаем пробельные символы, необходимые для форматирования текста
        if (text.Any(character => char.IsControl(character) && !char.IsWhiteSpace(character)))
        {
            throw CreateError("The file must contain plain text.");
        }
    }

    private static Encoding GetTextEncoding(byte[] fileBytes)
    {
        if (fileBytes.Length < 2)
        {
            return StrictUtf8Encoding;
        }

        // BOM (Byte Order Mark) показывает, в каком порядке читать байты UTF-16
        // Слева от | — BOM, справа — байты заглавной латинской буквы "A". Её номер в Unicode — U+0041
        // FF FE | 41 00 — UTF-16 LE (Little Endian), сначала младший байт 41
        // FE FF | 00 41 — UTF-16 BE (Big Endian), сначала старший байт 00
        if (fileBytes[0] == 0xFF && fileBytes[1] == 0xFE)
        {
            return StrictUtf16LittleEndian;
        }

        if (fileBytes[0] == 0xFE && fileBytes[1] == 0xFF)
        {
            return StrictUtf16BigEndian;
        }

        return StrictUtf8Encoding;
    }

    private static ValidationException CreateError(string message)
    {
        return new ValidationException(new[] { new ValidationFailure("Attachment", message) });
    }
}