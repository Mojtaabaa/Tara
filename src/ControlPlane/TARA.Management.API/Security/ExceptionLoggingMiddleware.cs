using System.Security.Claims;
using TARA.Application.Abstractions;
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
            logger.LogError(ex, "Unhandled exception");
            var user = context.User.FindFirstValue(ClaimTypes.Name);
            var publicId = await errorLogWriter.LogAsync(
                ex.Message,
                ex.GetType().FullName,
                ex.StackTrace,
                context.Request.Path,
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