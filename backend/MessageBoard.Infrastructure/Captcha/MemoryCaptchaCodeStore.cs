using MessageBoard.Application.Captcha;
using Microsoft.Extensions.Caching.Memory;

namespace MessageBoard.Infrastructure.Captcha;


/// <summary>
///     Временно хранит коды CAPTCHA в памяти API.
/// </summary>
public sealed class MemoryCaptchaCodeStore : ICaptchaCodeStore, IDisposable
{
    private const int MaxCachedCodes = 10_000;
    private readonly Lock _takeLock = new();
    private readonly MemoryCache _codes = new(new MemoryCacheOptions
    {
        // Это лимит количества кодов, а не байтов: размер каждой записи равен 1
        SizeLimit = MaxCachedCodes,

        // При переполнении не удаляем действующие коды ради новых
        CompactionPercentage = 0
    });


    public bool TryStore(Guid captchaId, string captchaCode, TimeSpan lifetime)
    {
        _codes.Set(captchaId, captchaCode, new MemoryCacheEntryOptions()
            .SetSize(1)
            .SetAbsoluteExpiration(lifetime));  // Чтение не продлевает срок действия кода

        // Set не сообщает, что код не поместился в кэш, поэтому проверяем это сами чрещ TryGet
        return _codes.TryGetValue(captchaId, out _);
    }


    public string? Take(Guid captchaId)
    {
        // Читаем и удаляем код под одной блокировкой, чтобы два запроса не получили один код.
        lock (_takeLock)
        {
            if (!_codes.TryGetValue(captchaId, out string? captchaCode))
            {
                return null;
            }

            _codes.Remove(captchaId);
            return captchaCode;
        }
    }


    public void Dispose() => _codes.Dispose();

}