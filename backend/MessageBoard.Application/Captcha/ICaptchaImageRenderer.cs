namespace MessageBoard.Application.Captcha;

public interface ICaptchaImageRenderer
{
    byte[] RenderPng(string captchaCode);
}