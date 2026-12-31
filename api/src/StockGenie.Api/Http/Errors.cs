using Microsoft.AspNetCore.WebUtilities;

namespace StockGenie.Api.Http;

public sealed record ErrorResponse(ErrorBody Error);

public sealed record ErrorBody(string Code, string Message);

/// <summary>Thrown anywhere in a request to answer with an error body.</summary>
public sealed class ApiException(int status, string code, string message) : Exception(message)
{
    public int Status { get; } = status;
    public string Code { get; } = code;

    public static ApiException NotFound() => new(404, "not_found", "찾을 수 없습니다.");

    public static ApiException Invalid(string message) => new(422, "validation", message);

    public static ApiException Conflict(string message) => new(409, "conflict", message);

    public static ApiException Unauthorized(string message) => new(401, "unauthorized", message);

    public static ApiException TooManyRequests(string message) => new(429, "too_many_requests", message);
}

public static class Errors
{
    public static void UseErrorResponses(this WebApplication app)
    {
        app.Use(async (context, next) =>
        {
            try
            {
                await next(context);
            }
            catch (ApiException e)
            {
                await WriteAsync(context, e.Status, e.Code, e.Message);
            }
            catch (Exception e) when (!context.RequestAborted.IsCancellationRequested && !context.Response.HasStarted)
            {
                app.Logger.LogError(e, "Request failed: {Method} {Path}", context.Request.Method, context.Request.Path);
                await WriteAsync(context, 500, "internal", "서버에서 문제가 생겼습니다.");
            }
        });

        // Statuses the framework sets without a body: failed binding, missing token, unknown path.
        app.UseStatusCodePages(pages =>
        {
            var status = pages.HttpContext.Response.StatusCode;
            var (code, message) = status switch
            {
                401 => ("unauthorized", "로그인이 필요합니다."),
                404 => ("not_found", "찾을 수 없습니다."),
                405 => ("method_not_allowed", "지원하지 않는 메서드입니다."),
                >= 500 => ("internal", "서버에서 문제가 생겼습니다."),
                _ => ("bad_request", $"요청의 형식이 올바르지 않습니다({ReasonPhrases.GetReasonPhrase(status)})."),
            };
            return WriteAsync(pages.HttpContext, status, code, message);
        });
    }

    private static Task WriteAsync(HttpContext context, int status, string code, string message)
    {
        context.Response.StatusCode = status;
        return context.Response.WriteAsJsonAsync(new ErrorResponse(new ErrorBody(code, message)));
    }
}
