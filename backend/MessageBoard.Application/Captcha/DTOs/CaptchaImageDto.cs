namespace MessageBoard.Application.Captcha.DTOs;




public sealed record CaptchaImageDto(Guid CaptchaId, byte[] PngBytes);

