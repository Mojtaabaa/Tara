using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using TARA.Contracts;
using TARA.Contracts.Links;
using TARA.Contracts.Security;
using TARA.Management.API.Security;
using TARA.Persistence;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}")]
public sealed class LinkQuarantineController(LinkTenantStore tenants, LinkService links) : LinkControllerBase(tenants)
{
    [HttpPost("quarantine")]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    public Task<IActionResult> QuarantineAsync(
        Guid environmentId, Guid linkId, [FromBody] LinkQuarantineRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.QuarantineAsync(access, linkId, request.Reason, ifMatch, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });

    [HttpPost("release")]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(typeof(LinkDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    public Task<IActionResult> ReleaseAsync(
        Guid environmentId, Guid linkId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var link = await links.ReleaseQuarantineAsync(access, linkId, ifMatch, cancellationToken);
            return OkWithEtag(link, link.ETag);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-security/blocklist")]
public sealed class LinkBlocklistController(LinkTenantStore tenants, LinkModerationService moderation) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkBlocklistEntryDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await moderation.ListBlocklistAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(typeof(LinkBlocklistEntryDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status409Conflict)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, [FromBody] CreateLinkBlocklistEntryRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await moderation.AddBlocklistAsync(access, request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpDelete("{entryId:guid}")]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(Guid environmentId, Guid entryId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await moderation.DeleteBlocklistAsync(access, entryId, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-abuse-reports")]
public sealed class LinkAbuseReportsController(LinkTenantStore tenants, LinkModerationService moderation) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkAbuseReportDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await moderation.ListAbuseReportsAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.Create)]
    [ProducesResponseType(typeof(LinkAbuseReportDto), StatusCodes.Status201Created)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, [FromBody] CreateLinkAbuseReportRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await moderation.CreateAbuseReportAsync(access, request, cancellationToken);
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPost("{reportId:guid}/resolve")]
    [Authorize(Policy = LinkPolicies.SecurityManage)]
    [ProducesResponseType(typeof(LinkAbuseReportDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> ResolveAsync(
        Guid environmentId, Guid reportId, [FromBody] ResolveLinkAbuseReportRequest request,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await moderation.ResolveAbuseReportAsync(access, reportId, request, cancellationToken));
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/security")]
public sealed class LinkSecurityController(LinkTenantStore tenants, LinkSecurityService security) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(LinkSecuritySettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status404NotFound)]
    public Task<IActionResult> GetAsync(Guid environmentId, Guid linkId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await security.GetAsync(access, linkId, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("password")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkSecuritySettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> SetPasswordAsync(
        Guid environmentId, Guid linkId, [FromBody] SetLinkPasswordRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Password:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await security.SetPasswordAsync(access, linkId, request.Password, ifMatch, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpDelete("password")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkSecuritySettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> ClearPasswordAsync(
        Guid environmentId, Guid linkId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Password:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await security.ClearPasswordAsync(access, linkId, ifMatch, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("usage")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkSecuritySettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> SetUsageAsync(
        Guid environmentId, Guid linkId, [FromBody] LinkUsageSettingsRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Usage:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await security.SetUsageLimitAsync(access, linkId, request, ifMatch, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });

    [HttpPut("access-policy")]
    [Authorize(Policy = LinkPolicies.Update)]
    [ProducesResponseType(typeof(LinkSecuritySettingsDto), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status422UnprocessableEntity)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status412PreconditionFailed)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status428PreconditionRequired)]
    public Task<IActionResult> SetAccessPolicyAsync(
        Guid environmentId, Guid linkId, [FromBody] LinkAccessPolicyRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:AccessPolicy:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var dto = await security.SetAccessPolicyAsync(access, linkId, request, ifMatch, cancellationToken);
            return OkWithEtag(dto, dto.ETag);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/{{linkId:guid}}/qr")]
public sealed class LinkQrController(LinkTenantStore tenants, LinkQrService qr, LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    private async Task EnsureQrQuotaAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        var tenantId = await policies.GetLinkTenantIdAsync(access.EnvironmentId, linkId, cancellationToken);
        await policies.EnsureFeatureAllowedAsync(access.EnvironmentId, tenantId, "qr", cancellationToken);
        var effective = await policies.GetEffectivePolicyAsync(access.EnvironmentId, tenantId, cancellationToken);
        if (effective.QrGenerationsPerMonth is { } limit)
            await policies.ConsumeMonthlyQuotaAsync(access.EnvironmentId, tenantId, "qr_month", limit, "qr_generations_per_month", cancellationToken);
    }
    [HttpPost]
    [Authorize(Policy = LinkPolicies.QrCode)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ValidationProblemDetails), StatusCodes.Status400BadRequest)]
    public Task<IActionResult> GenerateAsync(
        Guid environmentId, Guid linkId, [FromBody] LinkQrOptionsDto? options, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await EnsureQrQuotaAsync(access, linkId, cancellationToken);
            var result = await qr.GenerateForLinkAsync(access, linkId, options, cancellationToken);
            return File(result.Content, result.ContentType, result.FileName);
        });

    [HttpGet]
    [Authorize(Policy = LinkPolicies.QrCode)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> GetAsync(
        Guid environmentId,
        Guid linkId,
        [FromQuery] string format = "png",
        [FromQuery] int size = 512,
        [FromQuery] string foregroundColor = "#000000",
        [FromQuery] string backgroundColor = "#FFFFFF",
        [FromQuery] bool transparentBackground = false,
        [FromQuery] int quietZoneModules = 4,
        [FromQuery] string errorCorrectionLevel = "M",
        [FromQuery] int logoSizePercent = 20,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var options = new LinkQrOptionsDto(format, size, foregroundColor, backgroundColor, transparentBackground,
                quietZoneModules, errorCorrectionLevel, null, logoSizePercent);
            await EnsureQrQuotaAsync(access, linkId, cancellationToken);
            var result = await qr.GenerateForLinkAsync(access, linkId, options, cancellationToken);
            return File(result.Content, result.ContentType, result.FileName);
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-qr-templates")]
public sealed class LinkQrTemplatesController(LinkTenantStore tenants, LinkQrService qr) : LinkControllerBase(tenants)
{
    [HttpGet]
    [Authorize(Policy = LinkPolicies.View)]
    [ProducesResponseType(typeof(IReadOnlyList<LinkQrTemplateDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListAsync(Guid environmentId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await qr.ListTemplatesAsync(access, cancellationToken));
        });

    [HttpPost]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkQrTemplateDto), StatusCodes.Status201Created)]
    public Task<IActionResult> CreateAsync(
        Guid environmentId, [FromBody] UpsertLinkQrTemplateRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var created = await qr.UpsertTemplateAsync(access, null, request, null, cancellationToken);
            if (!string.IsNullOrEmpty(created.ETag)) Response.Headers.ETag = created.ETag;
            return StatusCode(StatusCodes.Status201Created, created);
        });

    [HttpPut("{templateId:guid}")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkQrTemplateDto), StatusCodes.Status200OK)]
    public Task<IActionResult> UpdateAsync(
        Guid environmentId, Guid templateId, [FromBody] UpsertLinkQrTemplateRequest request,
        [FromHeader(Name = "If-Match")] string? ifMatch, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var updated = await qr.UpsertTemplateAsync(access, templateId, request, ifMatch, cancellationToken);
            return OkWithEtag(updated, updated.ETag);
        });

    [HttpDelete("{templateId:guid}")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public Task<IActionResult> DeleteAsync(
        Guid environmentId, Guid templateId, [FromHeader(Name = "If-Match")] string? ifMatch,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            await qr.DeleteTemplateAsync(access, templateId, ifMatch, cancellationToken);
            return NoContent();
        });
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/links/bulk")]
public sealed class LinkBulkController(
    LinkTenantStore tenants,
    LinkService links,
    LinkQrService qr,
    LinkImportExportService jobs,
    LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpPost("create")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkBulkCreateResult), StatusCodes.Status200OK)]
    public Task<IActionResult> BulkCreateAsync(
        Guid environmentId, [FromBody] LinkBulkCreateRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await links.BulkCreateAsync(access, request, cancellationToken));
        });

    [HttpPost("update")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(BulkOperationResult), StatusCodes.Status200OK)]
    public Task<IActionResult> BulkUpdateAsync(
        Guid environmentId, [FromBody] LinkBulkUpdateRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await links.BulkUpdateAsync(access, request, cancellationToken));
        });

    [HttpPost("restore")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(BulkOperationResult), StatusCodes.Status200OK)]
    public Task<IActionResult> BulkRestoreAsync(
        Guid environmentId, [FromBody] BulkLinkIdsRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await links.BulkRestoreAsync(access, request, cancellationToken));
        });

    [HttpPost("qr")]
    [Authorize(Policy = LinkPolicies.QrCode)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> BulkQrAsync(
        Guid environmentId, [FromBody] BulkQrRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Qr:Enabled");
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var result = await qr.GenerateBulkZipAsync(access, request, cancellationToken);
            return File(result.Content, result.ContentType, result.FileName);
        });

    [HttpPost("import/preview")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkImportPreviewDto), StatusCodes.Status200OK)]
    [RequestSizeLimit(LinkImportExportService.MaxFileBytes + 65536)]
    public Task<IActionResult> PreviewImportAsync(
        Guid environmentId, IFormFile? file, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var content = await ReadFileAsync(file, cancellationToken);
            var preview = await jobs.PreviewImportAsync(access, content, file!.FileName, cancellationToken);
            var rowError = await policies.GetMaxBulkImportRowsErrorAsync(environmentId, access.IsTenantScoped ? access.TenantId : null, preview.TotalRows, cancellationToken);
            if (rowError is not null) throw new LinkPolicyException([rowError]);
            return Ok(preview);
        });

    [HttpPost("import")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkJobCreatedDto), StatusCodes.Status202Accepted)]
    [RequestSizeLimit(LinkImportExportService.MaxFileBytes + 65536)]
    public Task<IActionResult> ImportAsync(
        Guid environmentId, IFormFile? file, [FromForm] string duplicatePolicy = "Skip",
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var content = await ReadFileAsync(file, cancellationToken);
            var preview = await jobs.PreviewImportAsync(access, content, file!.FileName, cancellationToken);
            var rowError = await policies.GetMaxBulkImportRowsErrorAsync(environmentId, access.IsTenantScoped ? access.TenantId : null, preview.TotalRows, cancellationToken);
            if (rowError is not null) throw new LinkPolicyException([rowError]);
            var job = await jobs.CreateImportJobAsync(access, content, file!.FileName, duplicatePolicy, cancellationToken);
            return Accepted(job);
        });

    [HttpPost("export")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkJobCreatedDto), StatusCodes.Status202Accepted)]
    public Task<IActionResult> ExportAsync(
        Guid environmentId, [FromBody] LinkExportRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var job = await jobs.CreateExportJobAsync(access, request, cancellationToken);
            return Accepted(job);
        });

    [HttpGet("jobs")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(PagedResult<LinkJobDto>), StatusCodes.Status200OK)]
    public Task<IActionResult> ListJobsAsync(
        Guid environmentId, [FromQuery] int page = 1, [FromQuery] int pageSize = 20,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await jobs.ListJobsAsync(access, page, pageSize, cancellationToken));
        });

    [HttpGet("jobs/{jobId:guid}")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkJobDto), StatusCodes.Status200OK)]
    public Task<IActionResult> GetJobAsync(Guid environmentId, Guid jobId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await jobs.GetJobAsync(access, jobId, cancellationToken));
        });

    [HttpPost("jobs/{jobId:guid}/cancel")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(LinkJobDto), StatusCodes.Status200OK)]
    public Task<IActionResult> CancelJobAsync(Guid environmentId, Guid jobId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            return Ok(await jobs.CancelJobAsync(access, jobId, cancellationToken));
        });

    [HttpGet("jobs/{jobId:guid}/errors")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> JobErrorsAsync(Guid environmentId, Guid jobId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var json = await jobs.GetJobErrorReportAsync(access, jobId, cancellationToken);
            return File(System.Text.Encoding.UTF8.GetBytes(json), "application/json", $"link-job-{jobId:N}-errors.json");
        });

    [HttpGet("jobs/{jobId:guid}/download")]
    [Authorize(Policy = LinkPolicies.Bulk)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> DownloadJobAsync(Guid environmentId, Guid jobId, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Bulk:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var result = await jobs.GetJobDownloadAsync(access, jobId, cancellationToken);
            return File(result.Content, result.ContentType, result.FileName);
        });

    private static async Task<byte[]> ReadFileAsync(IFormFile? file, CancellationToken cancellationToken)
    {
        if (file is null)
            throw new LinkValidationException(["File is required."]);
        if (file.Length <= 0 || file.Length > LinkImportExportService.MaxFileBytes)
            throw new LinkValidationException(["File must be between 1 byte and 2 MB."]);
        await using var stream = file.OpenReadStream();
        using var memory = new MemoryStream();
        await stream.CopyToAsync(memory, cancellationToken);
        if (memory.Length > LinkImportExportService.MaxFileBytes)
            throw new LinkValidationException(["File exceeds the 2 MB limit."]);
        return memory.ToArray();
    }
}

[ApiController]
[Authorize]
[TypeFilter(typeof(LinkFeatureGate))]
[TypeFilter(typeof(LinkApiRateLimitFilter))]
[Route($"{ApiRoutes.ManagementApiBase}/environments/{{environmentId:guid}}/link-analytics")]
public sealed class LinkAdvancedAnalyticsController(
    LinkTenantStore tenants,
    LinkAnalyticsService analytics,
    LinkAnalyticsExportService exporter,
    LinkAnalyticsRollupService rollups,
    LinkAnalyticsPipeline pipeline,
    LinkCacheService cache,
    TaraDbContext db,
    LinkEnterprisePolicyService policies) : LinkControllerBase(tenants)
{
    [HttpGet("advanced")]
    [Authorize(Policy = LinkPolicies.AnalyticsView)]
    [ProducesResponseType(typeof(LinkAdvancedAnalyticsDto), StatusCodes.Status200OK)]
    public Task<IActionResult> AdvancedAsync(
        Guid environmentId,
        [FromQuery] DateTime? fromUtc, [FromQuery] DateTime? toUtc,
        [FromQuery] Guid? domainId, [FromQuery] Guid? categoryId, [FromQuery] Guid? tagId,
        [FromQuery] Guid? tenantId, [FromQuery] Guid? linkId,
        CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var scope = $"{(access.IsTenantScoped ? access.TenantId : null)}|{fromUtc:O}|{toUtc:O}|{domainId}|{categoryId}|{tagId}|{tenantId}|{linkId}";
            var result = await cache.GetOrCreateAsync(
                access.EnvironmentId,
                "advanced-analytics",
                scope,
                ct => analytics.GetAdvancedAsync(access, fromUtc, toUtc, domainId, categoryId, tagId, tenantId, linkId, ct),
                cancellationToken: cancellationToken);
            return Ok(result);
        });

    [HttpGet("cache/status")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkCacheStatusDto), StatusCodes.Status200OK)]
    public IActionResult CacheStatus() => Ok(new LinkCacheStatusDto(
        cache.Enabled, cache.Metrics.Hits, cache.Metrics.Misses, cache.Metrics.Invalidations, cache.Metrics.Errors));

    [HttpPost("cache/invalidate")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(StatusCodes.Status204NoContent)]
    public async Task<IActionResult> InvalidateCacheAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await ResolveAccessAsync(environmentId, cancellationToken);
        await cache.InvalidateEnvironmentAsync(environmentId, cancellationToken);
        return NoContent();
    }

    [HttpGet("advanced/export")]
    [Authorize(Policy = LinkPolicies.AnalyticsExport)]
    [ProducesResponseType(typeof(FileContentResult), StatusCodes.Status200OK)]
    public Task<IActionResult> ExportAsync(
        Guid environmentId,
        [FromQuery] string format = "csv",
        [FromQuery] DateTime? fromUtc = null, [FromQuery] DateTime? toUtc = null,
        [FromQuery] Guid? domainId = null, [FromQuery] Guid? categoryId = null, [FromQuery] Guid? tagId = null,
        [FromQuery] Guid? tenantId = null, [FromQuery] Guid? linkId = null,
        CancellationToken cancellationToken = default) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var policyTenant = access.IsTenantScoped ? access.TenantId : tenantId;
            var effective = await policies.GetEffectivePolicyAsync(environmentId, policyTenant, cancellationToken);
            if (effective.AnalyticsExportsPerMonth is { } exportLimit)
                await policies.ConsumeMonthlyQuotaAsync(environmentId, policyTenant, "analytics_export_month", exportLimit, "analytics_exports_per_month", cancellationToken);
            var result = await exporter.ExportAsync(access, fromUtc, toUtc, domainId, categoryId, tagId, tenantId, linkId, format, cancellationToken);
            return File(result.Content, result.ContentType, result.FileName);
        });

    [HttpPost("rollups/backfill")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkRollupChangeResponse), StatusCodes.Status202Accepted)]
    public Task<IActionResult> BackfillAsync(
        Guid environmentId, [FromBody] LinkRollupBackfillRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var changed = await rollups.BackfillAsync(access.EnvironmentId, request.FromUtc, request.ToUtc, cancellationToken);
            return Accepted(new LinkRollupChangeResponse(changed));
        });

    [HttpPost("rollups/reconcile")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkRollupChangeResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> ReconcileAsync(
        Guid environmentId, [FromBody] LinkReconcileRequest request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var changed = await rollups.ReconcileDayAsync(access.EnvironmentId, request.DayUtc, cancellationToken);
            return Ok(new LinkRollupChangeResponse(changed));
        });

    [HttpPost("retention/run")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkRetentionRunResponse), StatusCodes.Status200OK)]
    public Task<IActionResult> RunRetentionAsync(
        Guid environmentId, [FromBody] LinkRetentionRunRequest? request, CancellationToken cancellationToken) =>
        RunAsync(async () =>
        {
            RequireFeature("Tara:Link:Retention:Enabled");
            var access = await ResolveAccessAsync(environmentId, cancellationToken);
            var result = await rollups.RunRetentionAsync(request?.NowUtc, cancellationToken);
            return Ok(new LinkRetentionRunResponse(result.RawEventsDeleted, result.HourlyStatsDeleted,
                result.DailyStatsDeleted, result.DimensionStatsDeleted, result.EventsRolledUp,
                result.ExpiredJobPayloadsCleared));
        });

    [HttpGet("pipeline/status")]
    [Authorize(Policy = LinkPolicies.SettingsManage)]
    [ProducesResponseType(typeof(LinkAnalyticsPipelineStatusDto), StatusCodes.Status200OK)]
    public async Task<IActionResult> PipelineStatusAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        await ResolveAccessAsync(environmentId, cancellationToken);
        var metrics = pipeline.Metrics;
        var deadLetters = await Microsoft.EntityFrameworkCore.EntityFrameworkQueryableExtensions.CountAsync(db.LinkAnalyticsDeadLetters, cancellationToken);
        return Ok(new LinkAnalyticsPipelineStatusDto(
            metrics.Enqueued, metrics.QueueDropped, metrics.Published, metrics.PublishFailed,
            metrics.Consumed, metrics.ConsumerRetried, metrics.DeadLettered, metrics.FallbackLocal,
            metrics.EventLoss, deadLetters));
    }
}

[ApiController]
[Route($"{ApiRoutes.ManagementApiBase}/link-resolver")]
public sealed class LinkResolverInternalController(
    IConfiguration configuration,
    LinkSecurityService security) : ControllerBase
{
    [HttpPost("password/verify")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LinkPasswordVerifyResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> VerifyPasswordAsync(
        [FromBody] LinkPasswordVerifyRequest request,
        [FromHeader(Name = "X-Tara-Link-Node-Key")] string? nodeKey,
        CancellationToken cancellationToken)
    {
        var check = ValidateNodeKey(nodeKey);
        if (check is not null) return check;
        if (!configuration.GetValue("Tara:Link:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Password:Enabled", false))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails { Status = 503, Title = "Password feature disabled." });
        try
        {
            return Ok(await security.VerifyPasswordAsync(request, cancellationToken));
        }
        catch (LinkValidationException ex)
        {
            return BadRequest(new ProblemDetails { Status = 400, Title = "Validation failed", Detail = ex.Message });
        }
    }

    [HttpPost("usage/consume")]
    [AllowAnonymous]
    [ProducesResponseType(typeof(LinkUsageConsumeResponse), StatusCodes.Status200OK)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status400BadRequest)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status401Unauthorized)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status403Forbidden)]
    [ProducesResponseType(typeof(ProblemDetails), StatusCodes.Status503ServiceUnavailable)]
    public async Task<IActionResult> ConsumeUsageAsync(
        [FromBody] LinkUsageConsumeRequest request,
        [FromHeader(Name = "X-Tara-Link-Node-Key")] string? nodeKey,
        CancellationToken cancellationToken)
    {
        var check = ValidateNodeKey(nodeKey);
        if (check is not null) return check;
        if (!configuration.GetValue("Tara:Link:Enabled", false) ||
            !configuration.GetValue("Tara:Link:Usage:Enabled", false))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails { Status = 503, Title = "Usage feature disabled." });
        return Ok(await security.ConsumeUsageAsync(request, cancellationToken));
    }

    private IActionResult? ValidateNodeKey(string? provided)
    {
        var expected = configuration["Tara:Link:Resolver:ApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
            expected = configuration["Tara:Link:Analytics:IngestApiKey"];
        if (string.IsNullOrWhiteSpace(expected))
            return StatusCode(StatusCodes.Status503ServiceUnavailable, new ProblemDetails
            {
                Status = 503,
                Title = "Resolver internal API key is not configured.",
            });
        if (string.IsNullOrWhiteSpace(provided))
            return Unauthorized(new ProblemDetails { Status = 401, Title = "Missing node key." });
        var expectedHash = SHA256.HashData(Encoding.UTF8.GetBytes(expected));
        var providedHash = SHA256.HashData(Encoding.UTF8.GetBytes(provided));
        if (!CryptographicOperations.FixedTimeEquals(expectedHash, providedHash))
            return Unauthorized(new ProblemDetails { Status = 401, Title = "Invalid node key." });
        return null;
    }
}
