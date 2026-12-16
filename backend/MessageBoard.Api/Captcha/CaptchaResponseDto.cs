namespace MessageBoard.Api.Captcha;



public sealed record CaptchaResponseDto
{
    public required Guid CaptchaId { get; init; }

    public required string ImageDataUrl { get; init; }
}