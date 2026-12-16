using System.Security.Cryptography;
using MessageBoard.Application.Captcha.DTOs;
using MessageBoard.Application.Captcha.Exceptions;

namespace MessageBoard.Application.Captcha;

public sealed class CaptchaService(ICaptchaImageRenderer renderer, ICaptchaCodeStore codeStore)
{
    private const string Alphabet = "ABCDEFGHJKLMNPQRSTUVWXYZ23456789";
    private const int CodeLength = 6;
    private static readonly TimeSpan Lifetime = TimeSpan.FromMinutes(5);


    public CaptchaImageDto CreateCaptcha()
    {
        string captchaCode = RandomNumberGenerator.GetString(Alphabet, CodeLength);

        byte[] pngBytes = renderer.RenderPng(captchaCode);

        Guid captchaId = Guid.NewGuid();

        // Выдаём картинку только после сохранения кода, чтобы по её ID можно было проверить ответ.
        if (!codeStore.TryStore(captchaId, captchaCode, Lifetime))
        {
            throw new CaptchaUnavailableException();
        }

        return new CaptchaImageDto
        {
            CaptchaId = captchaId,
            PngBytes = pngBytes
        };
    }


    public bool VerifyCaptcha(Guid captchaId, string captchaText)
    {
        // Забираем код до сравнения: неверный ответ тоже расходует попытку.
        string? expectedCode = codeStore.Take(captchaId);
        return expectedCode is not null
            && string.Equals(expectedCode, captchaText, StringComparison.OrdinalIgnoreCase);
    }

}