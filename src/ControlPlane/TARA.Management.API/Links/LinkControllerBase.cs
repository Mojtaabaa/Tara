using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using TARA.Management.API.Security;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public abstract class LinkControllerBase(LinkTenantStore tenants) : ControllerBase
{
    protected LinkTenantStore Tenants { get; } = tenants;

    protected Task<LinkAccessContext> ResolveAccessAsync(Guid environmentId, CancellationToken cancellationToken) =>
        LinkControllerScope.ResolveAsync(HttpContext, Tenants, environmentId, cancellationToken);

    protected async Task<IActionResult> RunAsync(Func<Task<IActionResult>> action)
    {
        try
        {
            return await action();
        }
        catch (LinkFeatureDisabledException ex)
        {
            return Error(StatusCodes.Status404NotFound, "Feature disabled", ex.Message, "link_feature_disabled");
        }
        catch (LinkNotFoundException ex)
        {
            return Error(StatusCodes.Status404NotFound, "Not found", ex.Message);
        }
        catch (LinkForbiddenException ex)
        {
            return Error(StatusCodes.Status403Forbidden, "Forbidden", ex.Message);
        }
        catch (LinkConflictException ex)
        {
            return Error(StatusCodes.Status409Conflict, "Conflict", ex.Message, ex.Code);
        }
        catch (LinkQuotaExceededException ex)
        {
            if (ex.RetryAfterSeconds > 0) Response.Headers.RetryAfter = ex.RetryAfterSeconds.ToString();
            return Error(ex.RateLimited ? StatusCodes.Status429TooManyRequests : StatusCodes.Status409Conflict,
                ex.RateLimited ? "Quota rate exceeded" : "Quota exceeded", ex.Message, "quota_exceeded");
        }
        catch (LinkPreconditionRequiredException ex)
        {
            return Error(StatusCodes.Status428PreconditionRequired, "Precondition required", ex.Message);
        }
        catch (LinkPreconditionFailedException ex)
        {
            return Error(StatusCodes.Status412PreconditionFailed, "Precondition failed", ex.Message);
        }
        catch (LinkPolicyException ex)
        {
            var problem = new ProblemDetails
            {
                Status = StatusCodes.Status422UnprocessableEntity,
                Title = "Policy violation",
                Detail = ex.Message,
                Instance = HttpContext.Request.Path,
            };
            problem.Extensions["errors"] = ex.Errors.GroupBy(e => "policy").ToDictionary(g => g.Key, g => g.ToArray());
            problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
            return new ObjectResult(problem) { StatusCode = StatusCodes.Status422UnprocessableEntity };
        }
        catch (LinkValidationException ex)
        {
            return ValidationError(ex.Errors);
        }
        catch (DbUpdateConcurrencyException)
        {
            return Error(StatusCodes.Status412PreconditionFailed, "Precondition failed", "The resource was modified by another request.");
        }
        catch (DbUpdateException)
        {
            return Error(StatusCodes.Status409Conflict, "Conflict", "The operation conflicts with existing data.", "conflict");
        }
    }

    protected IActionResult ValidationError(IReadOnlyList<string> errors)
    {
        var dictionary = errors
            .Select((error, index) => (error, index))
            .GroupBy(x => $"error{x.index}")
            .ToDictionary(g => g.Key, g => g.Select(x => x.error).ToArray());
        var problem = new ValidationProblemDetails(dictionary)
        {
            Status = StatusCodes.Status400BadRequest,
            Title = "Validation failed",
            Instance = HttpContext.Request.Path,
        };
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return BadRequest(problem);
    }

    protected IActionResult Error(int statusCode, string title, string detail, string? code = null)
    {
        var problem = new ProblemDetails
        {
            Status = statusCode,
            Title = title,
            Detail = detail,
            Instance = HttpContext.Request.Path,
        };
        if (!string.IsNullOrEmpty(code))
            problem.Extensions["code"] = code;
        problem.Extensions["traceId"] = HttpContext.TraceIdentifier;
        return StatusCode(statusCode, problem);
    }

    protected IActionResult OkWithEtag(object value, string? etag)
    {
        if (!string.IsNullOrEmpty(etag))
            Response.Headers.ETag = etag;
        return Ok(value);
    }

    protected void RequireFeature(string configurationKey)
    {
        var configuration = HttpContext.RequestServices.GetRequiredService<IConfiguration>();
        if (!configuration.GetValue(configurationKey, false))
            throw new LinkFeatureDisabledException($"Enable {configurationKey} to use this TARA Link capability.");
    }
}

