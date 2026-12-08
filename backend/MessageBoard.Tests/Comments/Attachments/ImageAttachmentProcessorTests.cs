using FluentValidation;
using FluentValidation.Results;
using ImageMagick;
using MessageBoard.Infrastructure.Attachments;

namespace MessageBoard.Tests.Comments.Attachments;

public sealed class ImageAttachmentProcessorTests
{

    // Уменьшаем GIF с частичным вторым кадром и проверяем, что сохранились оба кадра и их задержки.
    [Fact]
    public void Process_LargeGif_ResizesAndKeepsAnimation()
    {
        using MagickImageCollection source = new();
        source.Add(new MagickImage(MagickColors.Red, 640, 320)
        {
            AnimationDelay = 10 // GIF задаёт задержку кадра в сотых долях секунды.
        });

        // Второй кадр хранит только синий участок. Page задаёт его смещение и размер всего холста.
        source.Add(new MagickImage(MagickColors.Blue, 200, 120)
        {
            Page = new MagickGeometry(x: 240, y: 80, width: 640, height: 320),
            AnimationDelay = 20
        });

        byte[] fileBytes = source.ToByteArray(MagickFormat.Gif);
        ImageAttachmentProcessor processor = new();

        (byte[] content, string contentType) = processor.Process("test.gif", fileBytes);

        using MagickImageCollection result = new();
        result.Read(content, MagickFormat.Gif);

        Assert.Equal("image/gif", contentType);
        Assert.Equal(2, result.Count);
        Assert.All(result, frame =>
        {
            Assert.Equal(320u, frame.Width);
            Assert.Equal(160u, frame.Height);
        });
        Assert.Equal(10u, result[0].AnimationDelay);
        Assert.Equal(20u, result[1].AnimationDelay);
    }


    // PNG с расширением .jpg отклоняется из-за несовпадения формата.
    [Fact]
    public void Process_PngWithJpgExtension_ThrowsValidationError()
    {
        using MagickImage source = new(MagickColors.Red, 160, 120);
        byte[] fileBytes = source.ToByteArray(MagickFormat.Png);
        ImageAttachmentProcessor processor = new();

        ValidationException error = Assert.Throws<ValidationException>(
            () => processor.Process("test.jpg", fileBytes));

        Assert.Equal("Attachment", Assert.Single(error.Errors).PropertyName);
    }


    // PNG с правильной сигнатурой и обрезанным заголовком даёт ошибку поля Attachment.
    [Fact]
    public void Process_PngWithIncompleteHeader_ThrowsValidationError()
    {
        using MagickImage source = new(MagickColors.Red, 160, 120);

        // Оставляем сигнатуру и часть заголовка, чтобы проверка дошла до декодера PNG.
        byte[] fileBytes = source.ToByteArray(MagickFormat.Png)[..16];
        ImageAttachmentProcessor processor = new();

        ValidationException error = Assert.Throws<ValidationException>(
            () => processor.Process("test.png", fileBytes));

        Assert.Equal("Attachment", Assert.Single(error.Errors).PropertyName);
    }


    // GIF из 101 маленького кадра отклоняется именно по лимиту числа кадров.
    [Fact]
    public void Process_GifWith101Frames_ThrowsFrameLimitError()
    {
        using MagickImageCollection source = new();

        // Цвета делают кадры различимыми, а малый размер позволяет проверить их число отдельно от пикселей.
        for (int index = 0; index < 101; index++)
        {
            IMagickColor<byte> color = index % 2 == 0 ? MagickColors.Red : MagickColors.Blue;
            source.Add(new MagickImage(color, 16, 16) { AnimationDelay = 10 });
        }

        byte[] fileBytes = source.ToByteArray(MagickFormat.Gif);
        ImageAttachmentProcessor processor = new();

        ValidationException error = Assert.Throws<ValidationException>(
            () => processor.Process("test.gif", fileBytes));

        ValidationFailure failure = Assert.Single(error.Errors);
        Assert.Equal("Attachment", failure.PropertyName);
        Assert.Equal("The image must have 100 frames or fewer.", failure.ErrorMessage);
    }



}