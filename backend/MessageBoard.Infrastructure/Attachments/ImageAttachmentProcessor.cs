using FluentValidation;
using FluentValidation.Results;
using ImageMagick;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.Attachments.Models;
using MessageBoard.Domain.Constants;
using System.Net.Mime;

namespace MessageBoard.Infrastructure.Attachments;

public sealed class ImageAttachmentProcessor : IImageAttachmentProcessor
{
    // До 100 кадров на GIF, чтобы ограничить нагрузку на сервер при декодировании и обработке кадров
    private const int MaxFrameCount = 100;
    private const uint MaxSourceSide = 8192; // Предел для ширины и высоты исходника в пикселях.

    // Оцениваем объём обработки по числу пикселей во всех полных кадрах.
    // В этот предел укладывается снимок 5712 × 4284 с камеры на 24 Мп.
    private const long MaxDecodedPixels = 25_000_000;


    public ProcessedImageAttachment Process(string fileName, byte[] fileBytes)
    {
        ArgumentNullException.ThrowIfNull(fileBytes);

        if (fileBytes.Length == 0 || fileBytes.Length > AttachmentLimits.ImageMaxSizeBytes)
        {
            throw CreateError($"Use a non-empty image file up to {AttachmentLimits.ImageMaxSizeMb} MB.");
        }

        (MagickFormat format, string contentType) = GetFormat(fileName, fileBytes);

        // При чтении файла Magick.NET загрузит кадры в frames. У обычного изображения кадр один.
        // Для анимированного GIF храним всю последовательность, чтобы собрать анимацию после уменьшения.
        using MagickImageCollection frames = new();

        ReadAndValidateFrames(frames, fileBytes, format);
        PrepareFramesForEncoding(frames, format);


        // Собираем изображение из обработанных кадров, сохраняя формат загруженного файла
        byte[] processedBytes = frames.ToByteArray(format);

        return new ProcessedImageAttachment(processedBytes, contentType);
    }


    
    private static void ReadAndValidateFrames(MagickImageCollection frames, byte[] fileBytes, MagickFormat format)
    {
        MagickReadSettings readSettings = new()
        {
            Format = format,    // Выбираем декодер для формата файла, проверенного по сигнатуре.

            // Запрашиваем один кадр сверх лимита, чтобы заметить превышение до декодирования
            FrameCount = MaxFrameCount + 1
        };

        try
        {
            // Ping читает размеры и сведения о кадрах без загрузки пикселей.
            // Проверяем лимиты по этим данным, прежде чем Read загрузит пиксели.
            frames.Ping(fileBytes, readSettings);
            ValidateImageLimits(frames);

            // Запоминаем число кадров из Ping, потому что Read заново заполнит frames.
            int expectedFrameCount = frames.Count;
            frames.Read(fileBytes, readSettings);   // Декодируем пиксели из исходных байтов файла.

            // Расхождение может означать, что при декодировании прочиталась только часть анимации.
            if (frames.Count != expectedFrameCount)
            {
                throw CreateError("The image could not be read.");
            }
        }
        // Ошибки чтения, перечисленные в фильтре, преобразуем в ошибку поля Attachment.
        // Остальные исключения доходят до общего обработчика API.
        catch (MagickException exception)
            when (exception is MagickCorruptImageErrorException or MagickCoderErrorException)
        {
            throw CreateError("The image could not be read.");
        }
    }

    // Если ширина или высота превышает допустимую, уменьшаем изображение
    // с сохранением пропорций. У GIF сохраняем анимацию.
    private static void PrepareFramesForEncoding(MagickImageCollection frames, MagickFormat format)
    {
        if (format == MagickFormat.Gif)
        {
            // Coalesce восстанавливает кадры GIF целиком из сохранённых участков.
            // Ноль в Page.Width или Page.Height означает, что размер этой стороны холста не задан.
            // При вызове Coalesce библиотека рассчитала бы эту сторону по размеру и смещению участка первого кадра.
            // Холст (canvas) мог бы оказаться больше, чем мы учли при проверке лимита пикселей.
            // Поэтому отклоняем такой GIF до сборки кадров.
            IMagickGeometry canvas = frames[0].Page;
            if (canvas.Width == 0 || canvas.Height == 0)
            {
                throw CreateError("The GIF has an invalid canvas size.");
            }

            // GIF может хранить только изменившийся участок и его место на холсте.
            // Coalesce собирает каждый кадр целиком, чтобы уменьшить всю картинку вместе с этим участком.
            frames.Coalesce();
        }

        // Задаём максимальные ширину и высоту. Greater включает режим «только уменьшать».
        MagickGeometry targetSize = new(AttachmentLimits.ImageMaxOutputWidth, AttachmentLimits.ImageMaxOutputHeight)
        {
            Greater = true
        };

        foreach (IMagickImage<byte> frame in frames)
        {
            // EXIF — сведения, записанные вместе с фото, в том числе указание, как его повернуть.
            // Сначала применяем поворот, чтобы при уменьшении учесть правильную ширину и высоту.
            frame.AutoOrient();
            frame.Resize(targetSize);  // При необходимости уменьшает кадр, сохраняя соотношение ширины и высоты.
            frame.Strip();             // Удаляет встроенные профили и комментарии, включая блок EXIF.
        }
    }


    private static (MagickFormat Format, string ContentType) GetFormat(string fileName, ReadOnlySpan<byte> fileBytes)
    {
        // Сигнатура — характерные байты в начале файла.
        // Сверяем сигнатуру с расширением файла. Так отклоняем, например, GIF с расширением .png.
        return Path.GetExtension(fileName)?.ToLowerInvariant() switch
        {
            ".jpg" or ".jpeg" when fileBytes.StartsWith<byte>([0xFF, 0xD8, 0xFF])
                => (MagickFormat.Jpeg, MediaTypeNames.Image.Jpeg),

            ".png" when fileBytes.StartsWith<byte>([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A])
                => (MagickFormat.Png, MediaTypeNames.Image.Png),

            // Сигнатуры GIF записываем текстом. Суффикс u8 даёт их байты UTF-8 для сравнения с началом файла.
            ".gif" when fileBytes.StartsWith("GIF87a"u8) || fileBytes.StartsWith("GIF89a"u8)
                => (MagickFormat.Gif, MediaTypeNames.Image.Gif),

            _ => throw CreateError("Use a valid JPG, PNG, or GIF file.")
        };
    }

    // Отклоняет слишком большие изображения по данным из заголовка файла,
    // до загрузки пикселей в память.
    private static void ValidateImageLimits(MagickImageCollection frames)
    {

        int frameCount = frames.Count;

        // Без кадров Max() ниже бросит исключение, читать нечего.
        if (frameCount == 0)
        {
            throw CreateError("The image could not be read.");
        }

        if (frameCount > MaxFrameCount)
        {
            throw CreateError($"The image must have {MaxFrameCount} frames or fewer.");
        }

        // GIF экономит место: кадр может хранить только изменившийся прямоугольник.
        // Width и Height описывают этот прямоугольник, а Page — всю картинку.
        // Берём полный размер: при обработке каждый кадр станет целой картинкой.
        uint width = frames.Max(frame => Math.Max(frame.Width, frame.Page.Width));
        uint height = frames.Max(frame => Math.Max(frame.Height, frame.Page.Height));

        if (width == 0 || height == 0 || width > MaxSourceSide || height > MaxSourceSide ||
            (long)width * height * frameCount > MaxDecodedPixels)
        {
            throw CreateError("The image is too large to process.");
        }
    }


    private static ValidationException CreateError(string message)
    {
        return new ValidationException(new[] { new ValidationFailure("Attachment", message) });
    }


}