using FluentValidation;
using MessageBoard.Application.Captcha;
using MessageBoard.Application.Comments;
using MessageBoard.Application.Comments.Attachments;
using MessageBoard.Application.Comments.Validation;
using Microsoft.Extensions.DependencyInjection;

namespace MessageBoard.Application;

public static class DependencyInjection
{
    public static IServiceCollection AddApplication(this IServiceCollection services)
    {
        services.AddValidatorsFromAssemblyContaining<CreateCommentRequestDtoValidator>();

        services.AddScoped<CaptchaService>();
        services.AddScoped<CommentService>();
        services.AddScoped<CommentAttachmentService>();

        return services;
    }
}