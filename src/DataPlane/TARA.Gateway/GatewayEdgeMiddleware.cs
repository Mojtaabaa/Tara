namespace TARA.Gateway;

public sealed class GatewayEdgeMiddleware(RequestDelegate next, Microsoft.Extensions.Options.IOptions<TaraGatewayOptions> options)
{
    public async Task InvokeAsync(HttpContext context)
    {
        var edge = options.Value;
        if (edge.EnableSecurityHeaders)
        {
            var headers = context.Response.Headers;
            headers.TryAdd("X-Content-Type-Options", "nosniff");
            headers.TryAdd("X-Frame-Options", "DENY");
            headers.TryAdd("Referrer-Policy", "no-referrer");
            headers.TryAdd("Content-Security-Policy", "default-src 'none'; frame-ancestors 'none'");
        }

        if (edge.EnableCors && HttpMethods.IsOptions(context.Request.Method))
        {
            ApplyCors(context, edge);
            context.Response.StatusCode = StatusCodes.Status204NoContent;
            return;
        }

        if (edge.EnableCors)
        {
            ApplyCors(context, edge);
        }

        await next(context);
    }

    private static void ApplyCors(HttpContext context, TaraGatewayOptions edge)
    {
        var origin = context.Request.Headers.Origin.ToString();
        if (string.IsNullOrEmpty(origin))
        {
            return;
        }

        if (edge.AllowedOrigins.Length > 0 &&
            !edge.AllowedOrigins.Contains(origin, StringComparer.OrdinalIgnoreCase))
        {
            return;
        }

        var headers = context.Response.Headers;
        headers["Access-Control-Allow-Origin"] = origin;
        headers["Access-Control-Allow-Methods"] = "GET,POST,PUT,PATCH,DELETE,OPTIONS";
        headers["Access-Control-Allow-Headers"] = "Authorization,Content-Type,X-Api-Key,X-Correlation-Id";
        headers["Vary"] = "Origin";
    }
}

public sealed class TaraGatewayOptions
{
    public const string SectionName = "Tara:Gateway:Edge";
    public bool EnableCors { get; set; } = true;
    public bool EnableSecurityHeaders { get; set; } = true;
    public string[] AllowedOrigins { get; set; } = [];
}