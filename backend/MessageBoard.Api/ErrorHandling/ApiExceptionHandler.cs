using FluentValidation;
using MessageBoard.Application.Captcha.Exceptions;
using MessageBoard.Application.Comments.Exceptions;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using System.Diagnostics;

namespace MessageBoard.Api.ErrorHandling;

public class ApiExceptionHandler : IExceptionHandler
{
    private readonly ILogger<ApiExceptionHandler> _logger;

    public ApiExceptionHandler(ILogger<ApiExceptionHandler> logger)
    {
        _logger = logger;
    }


    public async ValueTask<bool> TryHandleAsync(
        HttpContext httpContext,
        Exception exception,
        CancellationToken ct)
    {
        var traceId = Activity.Current?.Id ?? httpContext.TraceIdentifier;

        // Возвращаем ошибки валидации по полям для отображения на клиенте
        if (exception is ValidationException validationException)
        {
            var errors = validationException.Errors
                .GroupBy(error => error.PropertyName)
                .ToDictionary(
                    group => group.Key,
                    group => group.Select(error => error.ErrorMessage).ToArray());

            await Results.ValidationProblem(
                errors,
                extensions: new Dictionary<string, object?>
                {
                    ["traceId"] = traceId
                }
            ).ExecuteAsync(httpContext);

            return true;
        }


        ErrorInfo error = exception switch
        {
            ParentCommentNotFoundException => new(
                StatusCodes.Status404NotFound,
                "Parent comment not found.",
                "The specified parent comment does not exist."),

            CaptchaUnavailableException => new(
                StatusCodes.Status503ServiceUnavailable,
                "CAPTCHA is unavailable.",
                "Try again in a moment.",
                LogLevel.Warning,
                "CAPTCHA code cache is full."),

            BadHttpRequestException { StatusCode: < 500 } badRequest => new(
                badRequest.StatusCode,
                "Invalid request.",
                "The request could not be processed."),

            _ => new(
                (exception as BadHttpRequestException)?.StatusCode ?? StatusCodes.Status500InternalServerError,
                "Server error.",
                "An unexpected error occurred.",
                LogLevel.Error)
        };


        if (error.LogLevel != LogLevel.None)
        {
            // Ожидаемый отказ записываем без стека, внутреннюю ошибку — со стеком.
            Exception? loggedException = error.LogLevel == LogLevel.Error ? exception : null;
            _logger.Log(
                error.LogLevel,
                loggedException,
                "Request {Method} {Path} failed. TraceId: {TraceId}. {Reason}",
                httpContext.Request.Method,
                httpContext.Request.Path.Value,
                traceId,
                error.LogReason ?? error.Title);
        }


        // Не раскрываем внутренние ошибки клиенту: детали остаются в логах
        var problem = new ProblemDetails
        {
            Status = error.StatusCode,
            Title = error.Title,
            Detail = error.Detail
        };

        problem.Extensions["traceId"] = traceId;
        await Results.Problem(problem).ExecuteAsync(httpContext);

        return true;
    }



    private sealed record ErrorInfo(
        int StatusCode,
        string Title,
        string Detail,
        LogLevel LogLevel = LogLevel.None,
        string? LogReason = null
        );

}