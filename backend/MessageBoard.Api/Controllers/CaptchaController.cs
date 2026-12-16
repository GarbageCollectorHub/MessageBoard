using MessageBoard.Api.Captcha;
using MessageBoard.Application.Captcha;
using MessageBoard.Application.Captcha.DTOs;
using Microsoft.AspNetCore.Mvc;

namespace MessageBoard.Api.Controllers;

[ApiController]
[Route("api/captcha")]
public sealed class CaptchaController(CaptchaService captchaService) : ControllerBase
{

    [HttpPost]
    [ResponseCache(Location = ResponseCacheLocation.None, NoStore = true)]
    [ProducesResponseType<CaptchaResponseDto>(StatusCodes.Status200OK)]
    [ProducesResponseType<ProblemDetails>(StatusCodes.Status503ServiceUnavailable)]
    public ActionResult<CaptchaResponseDto> Create()
    {
        CaptchaImageDto captcha = captchaService.CreateCaptcha();

        string imageDataUrl = $"data:image/png;base64,{Convert.ToBase64String(captcha.PngBytes)}";

        return Ok(new CaptchaResponseDto
        {
            CaptchaId = captcha.CaptchaId,
            ImageDataUrl = imageDataUrl
        });
    }


}