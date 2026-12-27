using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.Filters;

namespace TARA.Management.API.Links;

public sealed class LinkFeatureGate(IConfiguration configuration) : IAsyncActionFilter
{
    public async Task OnActionExecutionAsync(ActionExecutingContext context, ActionExecutionDelegate next)
    {
        if (!configuration.GetValue("Tara:Link:Enabled", false))
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status404NotFound,
                Title = "TARA Link feature is disabled.",
                Detail = "Enable Tara:Link:Enabled to use this feature.",
                Instance = context.HttpContext.Request.Path,
            };
            problem.Extensions["code"] = "link_feature_disabled";
            problem.Extensions["traceId"] = context.HttpContext.TraceIdentifier;
            context.Result = new ObjectResult(problem) { StatusCode = StatusCodes.Status404NotFound };
            return;
        }

        await next();
    }
}
