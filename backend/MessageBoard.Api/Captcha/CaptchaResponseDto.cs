namespace MessageBoard.Api.Captcha;

public sealed record CaptchaResponseDto(Guid CaptchaId, string ImageDataUrl);