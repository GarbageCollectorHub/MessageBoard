namespace MessageBoard.Application.Captcha.DTOs;



public sealed record CaptchaImageDto
{
    public required Guid CaptchaId { get; init; }

    public required byte[] PngBytes { get; init; }
}