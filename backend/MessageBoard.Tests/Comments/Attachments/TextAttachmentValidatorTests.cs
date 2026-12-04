using System.Text;
using FluentValidation;
using MessageBoard.Application.Comments.Attachments;

namespace MessageBoard.Tests.Comments.Attachments;

public class TextAttachmentValidatorTests
{

    // Файл размером ровно 100 КиБ проходит проверку.
    [Fact]
    public void Validate_FileAtSizeLimit_AllowsFile()
    {
        byte[] fileBytes = new byte[100 * 1024];
        Array.Fill(fileBytes, (byte)'a');

        TextAttachmentValidator.Validate("test.TXT", fileBytes);
    }


    // Файл на один байт больше лимита отклоняется.
    [Fact]
    public void Validate_FileOverSizeLimit_Throws()
    {
        byte[] fileBytes = new byte[100 * 1024 + 1];
        Array.Fill(fileBytes, (byte)'a');

        Assert.Throws<ValidationException>(() => TextAttachmentValidator.Validate("test.txt", fileBytes));
    }


    // Отклоняем нулевой байт и байт, недопустимый в UTF-8.
    [Theory]
    [InlineData((byte)0x00)]
    [InlineData((byte)0xFF)]
    public void Validate_BinaryContent_Throws(byte value)
    {
        byte[] fileBytes = [value];

        Assert.Throws<ValidationException>(() => TextAttachmentValidator.Validate("test.txt", fileBytes));
    }


    // Принимаем UTF-8 с BOM и оба порядка байтов UTF-16.
    [Theory]
    [InlineData("utf-8")]
    [InlineData("utf-16")]
    [InlineData("utf-16BE")]
    public void Validate_SupportedEncodingWithBom_AllowsFile(string encodingName)
    {
        Encoding encoding = Encoding.GetEncoding(encodingName);
        byte[] fileBytes = [.. encoding.GetPreamble(), .. encoding.GetBytes("Test Ā\r\nПривет")];

        TextAttachmentValidator.Validate("test.txt", fileBytes);
    }


    // В этом файле UTF-16 без метки после чтения как UTF-8 обнаружатся нулевые символы.
    [Fact]
    public void Validate_Utf16WithoutBom_Throws()
    {
        byte[] fileBytes = Encoding.Unicode.GetBytes("Test");

        Assert.Throws<ValidationException>(() => TextAttachmentValidator.Validate("test.txt", fileBytes));
    }


    // Отклоняем пустой файл, файл из одной метки и неполный символ UTF-16.
    [Theory]
    [InlineData(new byte[] { })]
    [InlineData(new byte[] { 0xFF, 0xFE })]
    [InlineData(new byte[] { 0xFF, 0xFE, 0x41 })]
    public void Validate_EmptyOrIncompleteFile_Throws(byte[] fileBytes)
    {
        Assert.Throws<ValidationException>(() => TextAttachmentValidator.Validate("test.txt", fileBytes));
    }


    // UTF-32 LE отклоняется, даже если первые два байта совпадают с BOM UTF-16 LE.
    [Fact]
    public void Validate_Utf32WithBom_Throws()
    {
        byte[] fileBytes = [.. Encoding.UTF32.GetPreamble(), .. Encoding.UTF32.GetBytes("Test")];

        Assert.Throws<ValidationException>(() => TextAttachmentValidator.Validate("test.txt", fileBytes));
    }


    // При ошибке вызова с null получаем исключение с именем параметра.
    [Fact]
    public void Validate_NullFileBytes_ThrowsArgumentNullException()
    {
        Assert.Throws<ArgumentNullException>(
            "fileBytes", () => TextAttachmentValidator.Validate("test.txt", null!));
    }



}