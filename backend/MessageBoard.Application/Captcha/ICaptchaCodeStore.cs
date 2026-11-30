namespace MessageBoard.Application.Captcha;




/// <summary>
/// Хранит код по идентификатору CAPTCHA, чтобы сервер мог сверить его с ответом пользователя.
/// </summary>
public interface ICaptchaCodeStore
{
    bool TryStore(Guid captchaId, string captchaCode, TimeSpan lifetime);

    string? Take(Guid captchaId);

}
