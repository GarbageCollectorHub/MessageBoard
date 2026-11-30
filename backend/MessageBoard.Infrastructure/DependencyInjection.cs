using MessageBoard.Application.Captcha;
using MessageBoard.Application.Comments;
using MessageBoard.Infrastructure.Captcha;
using MessageBoard.Infrastructure.Persistence;
using MessageBoard.Infrastructure.Persistence.Repositories;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace MessageBoard.Infrastructure;

public static class DependencyInjection
{
    public static IServiceCollection AddInfrastructure(this IServiceCollection services,IConfiguration configuration)
    {
        var connectionString = configuration.GetConnectionString("MessageBoard");

        if (string.IsNullOrWhiteSpace(connectionString))
        {
            throw new InvalidOperationException("Database connection string 'ConnectionStrings:MessageBoard' is not configured.");
        }

        services.AddDbContext<MessageBoardDbContext>(options =>
        {
            options.UseSqlServer(connectionString, sql => sql.EnableRetryOnFailure());
        });

        services.AddScoped<ICommentRepository, CommentRepository>();
        services.AddSingleton<ICaptchaImageRenderer, CaptchaImageRenderer>();
        services.AddSingleton<ICaptchaCodeStore, MemoryCaptchaCodeStore>();

        return services;
    }
}