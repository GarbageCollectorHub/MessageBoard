using Microsoft.AspNetCore.RateLimiting;
using System.Diagnostics;
using System.Globalization;
using System.Net;
using System.Threading.RateLimiting;

namespace MessageBoard.Api.Configuration;


public static class RateLimitingConfiguration
{
    public const string CaptchaPolicy = "captcha";
    public const string CreateCommentPolicy = "create-comment";


    public static IServiceCollection AddApiRateLimiting(this IServiceCollection services, IConfiguration configuration)
    {
        IConfigurationSection limits = configuration.GetRequiredSection("RateLimiting");

        int captchaLimit = ReadLimit(limits, "CaptchaRequestsPerMinute");
        int commentLimit = ReadLimit(limits, "CommentRequestsPerMinute");

        services.AddRateLimiter(options =>
        {
            options.RejectionStatusCode = StatusCodes.Status429TooManyRequests;
            options.OnRejected = WriteRejectionAsync;

            // У каждой политики свой счётчик запросов для одного и того же IP.
            // Получение и обновление CAPTCHA не расходуют попытки отправки комментария.
            options.AddPolicy(CaptchaPolicy, context => CreateIpPartition(context, captchaLimit));

            options.AddPolicy(CreateCommentPolicy, context => CreateIpPartition(context, commentLimit));
        });

        return services;
    }


    // Проверяем настройки при запуске API, чтобы обнаружить ошибку конфигурации
    // до поступления первого запроса.
    private static int ReadLimit(IConfigurationSection section, string key)
    {
        int limit = section.GetValue<int>(key);

        if (limit <= 0)
        {
            throw new InvalidOperationException($"{section.Path}:{key} must be greater than zero.");
        }

        return limit;
    }


    // Для каждого IP-адреса создаётся отдельный счётчик запросов.
    private static RateLimitPartition<string> CreateIpPartition(HttpContext context, int permitLimit)
    {
        IPAddress? address = context.Connection.RemoteIpAddress;

        // Один IPv4-адрес может быть представлен в двух форматах,
        // например 192.0.2.1 и ::ffff:192.0.2.1.
        // Приводим их к одному виду, чтобы для одного IP не создавались разные счётчики.
        if (address?.IsIPv4MappedToIPv6 == true)
        {
            address = address.MapToIPv4();
        }

        // Если IP определить не удалось, такие запросы используют общий счётчик.
        string key = address?.ToString() ?? "unknown";

        return RateLimitPartition.GetFixedWindowLimiter(key, _ => new FixedWindowRateLimiterOptions
        {
            PermitLimit = permitLimit,
            Window = TimeSpan.FromMinutes(1),
            QueueLimit = 0 // При превышении лимита сразу отклоняем запрос, не помещая его в очередь.
        });
    }


    // Rate Limiter отклоняет запрос до вызова контроллера и без выбрасывания исключения.
    // Поэтому формируем ответ в том же формате ProblemDetails, что и для остальных ошибок API.
    private static async ValueTask WriteRejectionAsync(OnRejectedContext context, CancellationToken ct)
    {
        HttpContext httpContext = context.HttpContext;

        // Rate Limiter сообщает, через какое время клиент может повторить запрос.
        // В HTTP-заголовке Retry-After передаём это время в целых секундах.
        if (context.Lease.TryGetMetadata(MetadataName.RetryAfter, out TimeSpan retryAfter))
        {
            httpContext.Response.Headers.RetryAfter =
                Math.Ceiling(retryAfter.TotalSeconds).ToString(CultureInfo.InvariantCulture);
        }

        await Results.Problem(
            statusCode: StatusCodes.Status429TooManyRequests,
            title: "Too many requests.",
            detail: "Please wait before trying again.",
            extensions: new Dictionary<string, object?>
            {
                ["traceId"] = Activity.Current?.Id ?? httpContext.TraceIdentifier
            }).ExecuteAsync(httpContext);
    }
}