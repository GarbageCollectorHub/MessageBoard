using MessageBoard.Api.Comments;
using Microsoft.AspNetCore.Mvc.ApiExplorer;
using System.Text.Json.Nodes;

namespace MessageBoard.Api.Configuration;

public static class OpenApiConfiguration
{
    public static IServiceCollection AddApiDocumentation(this IServiceCollection services)
    {
        services.AddOpenApi(options =>
        {
            options.AddSchemaTransformer((schema, context, _) =>
            {
                ApiParameterDescription? parameter = context.ParameterDescription;

                if (parameter is null ||
                    parameter.ParameterDescriptor.ParameterType != typeof(CreateCommentFormDto))
                {
                    return Task.CompletedTask;
                }

                // Swagger подставляет примеры в отдельные поля multipart-формы.
                string? example = parameter.ModelMetadata?.PropertyName switch
                {
                    nameof(CreateCommentFormDto.UserName) => "TestUser",
                    nameof(CreateCommentFormDto.Email) => "test@example.com",
                    nameof(CreateCommentFormDto.HomePage) => "https://example.com",
                    nameof(CreateCommentFormDto.Text) => "Test comment.",
                    _ => null
                };

                if (example is not null)
                {
                    schema.Examples = [JsonValue.Create(example)];
                }

                return Task.CompletedTask;
            });
        });

        return services;
    }


    public static WebApplication UseApiDocumentation(this WebApplication app)
    {
        if (app.Environment.IsDevelopment())
        {
            app.UseStaticFiles();
            app.MapOpenApi();

            app.UseSwaggerUI(options =>
            {
                options.SwaggerEndpoint("/openapi/v1.json", "MessageBoard API v1");
                options.InjectJavascript("/swagger/comments-captcha.js");
            });
        }

        return app;
    }

}