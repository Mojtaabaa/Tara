using System.Security.Claims;
using TARA.Application.Abstractions;
using TARA.Common.Security;
using TARA.Contracts;

namespace TARA.Management.API.Security;

public sealed class ExceptionLoggingMiddleware(RequestDelegate next, ILogger<ExceptionLoggingMiddleware> logger)
{
    public async Task InvokeAsync(HttpContext context, IErrorLogWriter errorLogWriter)
    {
        try
        {
            await next(context);
        }
        catch (Exception ex)
        {
            var safeMessage = SensitiveDataRedactor.RedactText(ex.Message) ?? "Unhandled exception";
            logger.LogError(
                "Unhandled {ExceptionType}: {Message}",
                ex.GetType().FullName,
                safeMessage);

            var user = context.User.FindFirstValue(ClaimTypes.Name);
            var publicId = await errorLogWriter.LogAsync(
                safeMessage,
                ex.GetType().FullName,
                ex.StackTrace,
                SensitiveDataRedactor.RedactUrl(context.Request.Path.Value) ?? context.Request.Path.Value,
                context.Request.Method,
                StatusCodes.Status500InternalServerError,
                user,
                context.TraceIdentifier,
                context.RequestAborted);

            context.Response.StatusCode = StatusCodes.Status500InternalServerError;
            context.Response.ContentType = "application/json";
            await context.Response.WriteAsJsonAsync(new
            {
                title = "An unexpected error occurred.",
                publicId,
                publicUrl = $"{ApiRoutes.ManagementApiBase}/public/errors/{publicId:D}",
            }, context.RequestAborted);
        }
    }
}
