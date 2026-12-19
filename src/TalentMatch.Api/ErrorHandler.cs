using System.Net;
using Microsoft.AspNetCore.Diagnostics;
using Microsoft.AspNetCore.Mvc;
using TalentMatch.Application;

namespace TalentMatch.Api;

// Turns expected failures into a short message the UI can show. The full detail still goes to
// the log. Anything else falls through to a plain 500, so real bugs aren't mislabelled.
public class ErrorHandler(ILogger<ErrorHandler> logger) : IExceptionHandler
{
    public async ValueTask<bool> TryHandleAsync(HttpContext context, Exception exception, CancellationToken ct)
    {
        (HttpStatusCode Status, string Message)? answer = exception switch
        {
            RejectedException => (HttpStatusCode.BadRequest, exception.Message),
            NotSignedInException => (HttpStatusCode.Unauthorized, exception.Message),
            ForbiddenException => (HttpStatusCode.Forbidden, exception.Message),
            MissingApiKeyException => (HttpStatusCode.ServiceUnavailable, exception.Message),
            ModelOutputException => (HttpStatusCode.BadGateway, "The AI returned an answer the app couldn't use. Try again."),

            // How HttpClient reports its own timeout, as opposed to the browser closing the request.
            TaskCanceledException { InnerException: TimeoutException } =>
                (HttpStatusCode.GatewayTimeout, "The AI provider took too long to answer. Try again in a minute."),
            HttpRequestException http => Describe(http),
            _ => null,
        };
        if (answer is not { } a) return false;

        if ((int)a.Status >= 500) logger.LogError(exception, "Request failed: {Message}", a.Message);

        context.Response.StatusCode = (int)a.Status;
        await context.Response.WriteAsJsonAsync(
            new ProblemDetails { Status = (int)a.Status, Detail = a.Message },
            options: null, contentType: "application/problem+json", cancellationToken: ct);
        return true;
    }

    private static (HttpStatusCode, string) Describe(HttpRequestException http) => http.StatusCode switch
    {
        HttpStatusCode.TooManyRequests when http is ProviderException { DailyQuotaExhausted: true } =>
            (HttpStatusCode.ServiceUnavailable, "The AI provider's daily quota for this model is used up (free tiers are small). It resets daily - or set Chat:Model to a different model, or enable billing."),
        HttpStatusCode.TooManyRequests =>
            (HttpStatusCode.ServiceUnavailable, "The AI provider is rate-limiting requests. Wait a moment and try again."),
        HttpStatusCode.BadGateway or HttpStatusCode.ServiceUnavailable or HttpStatusCode.GatewayTimeout =>
            (HttpStatusCode.ServiceUnavailable, "The AI provider is overloaded right now, even after several retries. Try again in a minute."),
        HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden =>
            (HttpStatusCode.BadGateway, "The AI provider rejected the API key. Check Chat:ApiKey."),
        HttpStatusCode.NotFound =>
            (HttpStatusCode.BadGateway, "The AI provider doesn't recognise the configured model. Check Chat:Model and Chat:EmbeddingModel."),
        null => (HttpStatusCode.BadGateway, "Couldn't reach the AI provider. Check your network connection."),
        _ => (HttpStatusCode.BadGateway, $"The AI provider returned an error ({(int)http.StatusCode})."),
    };
}
