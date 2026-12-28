using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;
using TARA.Contracts.Links;
using TARA.Persistence.Entities;

namespace TARA.Persistence.Links;

public sealed class LinkExperimentService(
    TaraDbContext db,
    LinkTenantStore tenants,
    LinkRoutingHistoryWriter history,
    LinkCacheService? cache = null)
{
    public async Task<IReadOnlyList<LinkExperimentDto>> ListAsync(
        LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var rows = await db.LinkExperiments.AsNoTracking()
            .Where(e => e.LinkId == linkId)
            .Include(e => e.Variants)
            .OrderByDescending(e => e.CreatedUtc)
            .ToListAsync(cancellationToken);
        return rows.Select(Map).ToList();
    }

    public async Task<LinkExperimentDto> GetAsync(
        LinkAccessContext access, Guid linkId, Guid experimentId, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken);
        return Map(row);
    }

    public async Task<LinkExperimentDto> CreateAsync(
        LinkAccessContext access, Guid linkId, SaveLinkExperimentRequest request, CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        if (await db.LinkExperiments.AnyAsync(e => e.LinkId == linkId && e.Name == request.Name.Trim(), cancellationToken))
            throw new LinkConflictException("An experiment with this name already exists for the link.", "experiment_name_conflict");
        var errors = await ValidateRequestAsync(link, request, cancellationToken);
        if (errors.Count > 0) throw new LinkValidationException(errors);

        var now = DateTime.UtcNow;
        var row = new LinkExperimentRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = link.TenantId,
            LinkId = linkId,
            Name = request.Name.Trim(),
            Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim(),
            Status = "Draft",
            Metric = string.IsNullOrWhiteSpace(request.Metric) ? "Redirects" : request.Metric.Trim(),
            StartUtc = request.StartUtc,
            EndUtc = request.EndUtc,
            Salt = Convert.ToHexString(RandomNumberGenerator.GetBytes(16)).ToLowerInvariant(),
            CreatedUtc = now,
            CreatedBy = access.Actor,
            UpdatedUtc = now,
            UpdatedBy = access.Actor,
        };
        var index = 0;
        foreach (var variant in request.Variants!)
        {
            row.Variants.Add(new LinkExperimentVariantRecord
            {
                Id = Guid.NewGuid(),
                ExperimentId = row.Id,
                Name = variant.Name.Trim(),
                DestinationId = variant.DestinationId,
                Weight = variant.Weight,
                IsControl = variant.IsControl,
                IsEnabled = variant.IsEnabled,
            });
            index++;
        }
        db.LinkExperiments.Add(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "Experiment", row.Id, "experiment_created",
            $"Experiment '{row.Name}' created with {row.Variants.Count} variants", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return Map(await LoadExperimentAsync(access, linkId, row.Id, tracking: false, cancellationToken));
    }

    public async Task<LinkExperimentDto> UpdateAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid experimentId,
        SaveLinkExperimentRequest request,
        string? ifMatch,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        var row = await LoadExperimentAsync(access, linkId, experimentId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (row.Status is not ("Draft" or "Paused"))
            throw new LinkConflictException("Only Draft or Paused experiments can be edited.", "experiment_not_editable");
        var errors = await ValidateRequestAsync(link, request, cancellationToken);
        if (errors.Count > 0) throw new LinkValidationException(errors);
        var duplicateName = await db.LinkExperiments.AnyAsync(e =>
            e.LinkId == linkId && e.Id != experimentId && e.Name == request.Name.Trim(), cancellationToken);
        if (duplicateName)
            throw new LinkConflictException("An experiment with this name already exists for the link.", "experiment_name_conflict");

        row.Name = request.Name.Trim();
        row.Description = string.IsNullOrWhiteSpace(request.Description) ? null : request.Description.Trim();
        row.Metric = string.IsNullOrWhiteSpace(request.Metric) ? "Redirects" : request.Metric.Trim();
        row.StartUtc = request.StartUtc;
        row.EndUtc = request.EndUtc;
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        db.LinkExperimentVariants.RemoveRange(row.Variants);
        row.Variants.Clear();
        foreach (var variant in request.Variants!)
        {
            row.Variants.Add(new LinkExperimentVariantRecord
            {
                Id = Guid.NewGuid(),
                ExperimentId = row.Id,
                Name = variant.Name.Trim(),
                DestinationId = variant.DestinationId,
                Weight = variant.Weight,
                IsControl = variant.IsControl,
                IsEnabled = variant.IsEnabled,
            });
        }
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateConcurrencyException)
        {
            db.ChangeTracker.Clear();
            throw new LinkPreconditionFailedException("The experiment was modified by another request.");
        }
        await history.WriteAsync(access, linkId, "Experiment", row.Id, "experiment_updated",
            $"Experiment '{row.Name}' updated", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return Map(await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken));
    }

    public async Task DeleteAsync(
        LinkAccessContext access, Guid linkId, Guid experimentId, string? ifMatch, CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await LoadExperimentAsync(access, linkId, experimentId, tracking: true, cancellationToken);
        LinkEtag.EnsureIfMatch(ifMatch, CurrentEtag(row));
        if (row.Status != "Draft")
            throw new LinkConflictException("Only Draft experiments can be deleted; use rollback/stop for active history.", "experiment_not_deletable");
        db.LinkExperiments.Remove(row);
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "Experiment", experimentId, "experiment_deleted",
            $"Experiment '{row.Name}' deleted", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
    }

    public async Task<LinkExperimentDto> ChangeStatusAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid experimentId,
        string action,
        CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await LoadExperimentAsync(access, linkId, experimentId, tracking: true, cancellationToken);
        var now = DateTime.UtcNow;
        switch (action.Trim().ToLowerInvariant())
        {
            case "start":
                if (row.Status is not ("Draft" or "Paused"))
                    throw new LinkConflictException("Experiment can only be started from Draft or Paused.", "invalid_experiment_transition");
                if (row.EndUtc.HasValue && row.EndUtc <= now)
                    throw new LinkValidationException(["Experiment end date has already passed."]);
                if (row.Variants.Count(v => v.IsEnabled) < 2)
                    throw new LinkValidationException(["At least two enabled variants are required to start an experiment."]);
                if (await db.LinkExperiments.AnyAsync(e => e.LinkId == linkId && e.Id != experimentId && e.Status == "Running", cancellationToken))
                    throw new LinkConflictException("Another experiment is already running for this link.", "experiment_already_running");
                row.Status = "Running";
                break;
            case "pause":
                if (row.Status != "Running")
                    throw new LinkConflictException("Only Running experiments can be paused.", "invalid_experiment_transition");
                row.Status = "Paused";
                break;
            case "resume":
                if (row.Status != "Paused")
                    throw new LinkConflictException("Only Paused experiments can be resumed.", "invalid_experiment_transition");
                if (row.EndUtc.HasValue && row.EndUtc <= now)
                    throw new LinkValidationException(["Experiment end date has already passed."]);
                if (await db.LinkExperiments.AnyAsync(e => e.LinkId == linkId && e.Id != experimentId && e.Status == "Running", cancellationToken))
                    throw new LinkConflictException("Another experiment is already running for this link.", "experiment_already_running");
                row.Status = "Running";
                break;
            case "stop":
                if (row.Status is not ("Running" or "Paused"))
                    throw new LinkConflictException("Only Running or Paused experiments can be stopped.", "invalid_experiment_transition");
                row.Status = "Stopped";
                break;
            case "rollback":
                if (row.Status is not ("Running" or "Paused" or "Stopped" or "Completed"))
                    throw new LinkConflictException("Experiment cannot be rolled back from its current state.", "invalid_experiment_transition");
                row.Status = "RolledBack";
                row.WinnerVariantId = null;
                break;
            default:
                throw new LinkValidationException(["Action must be start, pause, resume, stop or rollback."]);
        }
        row.UpdatedUtc = now;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "Experiment", row.Id, $"experiment_{action.ToLowerInvariant()}",
            $"Experiment '{row.Name}' action {action}", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return Map(await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken));
    }

    public async Task<LinkExperimentDto> SelectWinnerAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid experimentId,
        Guid variantId,
        CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var row = await LoadExperimentAsync(access, linkId, experimentId, tracking: true, cancellationToken);
        if (row.Status == "Running")
            throw new LinkConflictException("Stop or pause the experiment before manual winner selection.", "experiment_running");
        if (row.Status is "Draft" or "RolledBack" or "Deleted")
            throw new LinkConflictException("Winner selection is not allowed in this experiment state.", "invalid_experiment_transition");
        var variant = row.Variants.FirstOrDefault(v => v.Id == variantId)
            ?? throw new LinkValidationException(["Variant does not belong to this experiment."]);
        if (!variant.IsEnabled)
            throw new LinkValidationException(["Winner variant must be enabled."]);
        row.WinnerVariantId = variantId;
        row.Status = "Completed";
        row.UpdatedUtc = DateTime.UtcNow;
        row.UpdatedBy = access.Actor;
        await db.SaveChangesAsync(cancellationToken);
        await history.WriteAsync(access, linkId, "Experiment", row.Id, "experiment_winner_selected",
            $"Winner variant '{variant.Name}' selected", cancellationToken);
        await db.SaveChangesAsync(cancellationToken);
        await InvalidateAsync(access.EnvironmentId, cancellationToken);
        return Map(await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken));
    }

    public async Task<LinkConversionEventDto> RecordConversionAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid experimentId,
        CreateConversionEventRequest request,
        CancellationToken cancellationToken)
    {
        var link = await FindLinkAsync(access, linkId, cancellationToken);
        var experiment = await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken);
        var eventName = request.EventName?.Trim() ?? string.Empty;
        if (eventName.Length is 0 or > 128 || eventName.Any(char.IsControl))
            throw new LinkValidationException(["EventName must be between 1 and 128 characters."]);
        if (request.Value is { Length: > 256 })
            throw new LinkValidationException(["Value must be at most 256 characters."]);
        var idempotencyKey = string.IsNullOrWhiteSpace(request.IdempotencyKey) ? null : request.IdempotencyKey.Trim();
        if (idempotencyKey is { Length: > 128 })
            throw new LinkValidationException(["IdempotencyKey must be at most 128 characters."]);
        if (idempotencyKey is not null)
        {
            var existing = await db.LinkConversionEvents.AsNoTracking().FirstOrDefaultAsync(
                c => c.EnvironmentId == access.EnvironmentId && c.IdempotencyKey == idempotencyKey, cancellationToken);
            if (existing is not null)
            {
                if (existing.LinkId != linkId || existing.ExperimentId != experimentId)
                    throw new LinkConflictException("IdempotencyKey was reused for a different experiment.", "conversion_idempotency_conflict");
                return new LinkConversionEventDto(existing.Id, existing.ExperimentId, existing.VariantId,
                    existing.EventName, existing.OccurredUtc, Duplicate: true);
            }
        }
        if (experiment.Status is "Draft" or "RolledBack")
            throw new LinkConflictException("Conversions cannot be recorded for Draft or RolledBack experiments.", "experiment_inactive");

        Guid? variantId = request.VariantId;
        var visitorKey = request.VisitorKey?.Trim();
        if (string.IsNullOrWhiteSpace(visitorKey))
            throw new LinkValidationException(["VisitorKey is required for conversion attribution."]);
        var eligible = experiment.Variants.Where(v => v.IsEnabled && v.Weight > 0)
            .Select(v => (v.Id, v.Weight)).ToList();
        if (eligible.Count == 0)
            throw new LinkValidationException(["Experiment has no enabled weighted variants."]);
        var assignedId = LinkRoutingEngine.SelectWeightedByHash(eligible, visitorKey, $"{experiment.Salt}:{experiment.Id:N}");
        if (variantId.HasValue)
        {
            if (experiment.Variants.All(v => v.Id != variantId.Value))
                throw new LinkValidationException(["VariantId does not belong to this experiment."]);
            if (variantId.Value != assignedId)
                throw new LinkValidationException(["VariantId does not match the stable visitor assignment."]);
        }
        else
        {
            variantId = assignedId;
        }

        var visitorHash = Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(visitorKey))).ToLowerInvariant();
        var now = DateTime.UtcNow;
        var row = new LinkConversionEventRecord
        {
            Id = Guid.NewGuid(),
            EnvironmentId = access.EnvironmentId,
            TenantId = link.TenantId,
            LinkId = linkId,
            ExperimentId = experimentId,
            VariantId = variantId,
            EventName = eventName,
            VisitorKeyHash = visitorHash,
            Value = request.Value?.Trim(),
            IdempotencyKey = idempotencyKey,
            OccurredUtc = now,
            ReceivedUtc = now,
        };
        db.LinkConversionEvents.Add(row);
        try
        {
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (DbUpdateException) when (idempotencyKey is not null)
        {
            db.Entry(row).State = EntityState.Detached;
            var existing = await db.LinkConversionEvents.AsNoTracking().FirstOrDefaultAsync(
                c => c.EnvironmentId == access.EnvironmentId && c.IdempotencyKey == idempotencyKey, cancellationToken);
            if (existing is not null)
                return new LinkConversionEventDto(existing.Id, existing.ExperimentId, existing.VariantId,
                    existing.EventName, existing.OccurredUtc, Duplicate: true);
            throw;
        }
        return new LinkConversionEventDto(row.Id, row.ExperimentId, row.VariantId, row.EventName, row.OccurredUtc, Duplicate: false);
    }

    public async Task<LinkExperimentAnalyticsDto> GetAnalyticsAsync(
        LinkAccessContext access,
        Guid linkId,
        Guid experimentId,
        DateTime? fromUtc,
        DateTime? toUtc,
        CancellationToken cancellationToken)
    {
        await FindLinkAsync(access, linkId, cancellationToken);
        var experiment = await LoadExperimentAsync(access, linkId, experimentId, tracking: false, cancellationToken);
        var now = DateTime.UtcNow;
        var from = (fromUtc ?? now.AddDays(-30)).ToUniversalTime();
        var to = (toUtc ?? now).ToUniversalTime();
        if (to <= from) throw new LinkValidationException(["toUtc must be greater than fromUtc."]);

        var events = await db.LinkClickEvents.AsNoTracking()
            .Where(e => e.EnvironmentId == access.EnvironmentId && e.LinkId == linkId &&
                        e.ExperimentId == experiment.Id && e.OccurredUtc >= from && e.OccurredUtc <= to)
            .ToListAsync(cancellationToken);
        var conversions = await db.LinkConversionEvents.AsNoTracking()
            .Where(c => c.EnvironmentId == access.EnvironmentId && c.ExperimentId == experiment.Id &&
                        c.OccurredUtc >= from && c.OccurredUtc <= to)
            .ToListAsync(cancellationToken);
        var conversionAvailable = conversions.Count > 0;

        var success = events.Where(e => IsSuccess(e.Outcome)).ToList();
        var totalRedirects = success.Count;
        var variants = new List<LinkExperimentVariantAnalyticsDto>();
        foreach (var variant in experiment.Variants.OrderBy(v => v.IsControl ? 0 : 1).ThenBy(v => v.Id))
        {
            var variantEvents = events.Where(e => e.VariantId == variant.Id).ToList();
            var variantSuccess = variantEvents.Where(e => IsSuccess(e.Outcome)).ToList();
            var errors = variantEvents.Count - variantSuccess.Count;
            var unique = variantEvents.Where(e => !string.IsNullOrEmpty(e.VisitorKey))
                .Select(e => e.VisitorKey!).Distinct(StringComparer.Ordinal).LongCount();
            var variantConversions = conversions.LongCount(c => c.VariantId == variant.Id);
            variants.Add(new LinkExperimentVariantAnalyticsDto(
                variant.Id,
                variant.Name,
                variant.IsControl,
                variant.Weight,
                variantSuccess.LongCount(),
                errors,
                unique,
                variantEvents.Count == 0 ? 0 : Math.Round(errors * 100.0 / variantEvents.Count, 2),
                totalRedirects == 0 ? 0 : Math.Round(variantSuccess.LongCount() * 100.0 / totalRedirects, 2),
                variantConversions));
        }

        var unassigned = events.Where(e => e.VariantId == null || e.VariantId == Guid.Empty).ToList();
        if (unassigned.Count > 0)
        {
            var uSuccess = unassigned.Where(e => IsSuccess(e.Outcome)).ToList();
            variants.Add(new LinkExperimentVariantAnalyticsDto(
                Guid.Empty,
                "Unassigned",
                false,
                0,
                uSuccess.Count,
                unassigned.Count - uSuccess.Count,
                unassigned.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct().LongCount(),
                Math.Round((unassigned.Count - uSuccess.Count) * 100.0 / unassigned.Count, 2),
                totalRedirects == 0 ? 0 : Math.Round(uSuccess.Count * 100.0 / totalRedirects, 2),
                0));
        }

        static IReadOnlyList<LinkExperimentDimensionDto> Dimensions(IEnumerable<LinkClickEventRecord> source, Func<LinkClickEventRecord, string> key) =>
            source.GroupBy(e => string.IsNullOrWhiteSpace(key(e)) ? "Unknown" : key(e))
                .Select(g => new LinkExperimentDimensionDto(
                    g.Key,
                    g.LongCount(e => IsSuccess(e.Outcome)),
                    g.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct().LongCount()))
                .OrderByDescending(x => x.Clicks)
                .ThenBy(x => x.Name, StringComparer.Ordinal)
                .ToList();

        return new LinkExperimentAnalyticsDto(
            experiment.Id,
            linkId,
            experiment.Status,
            experiment.Metric,
            conversionAvailable,
            conversionAvailable ? $"Conversions recorded ({conversions.Count} events)" : "Not Available — no valid conversion events recorded",
            from,
            to,
            totalRedirects,
            events.Count - totalRedirects,
            variants,
            Dimensions(events, e => e.DeviceType ?? "Unknown"),
            Dimensions(events, e => e.CountryCode ?? "Unknown"),
            events.Where(e => IsSuccess(e.Outcome))
                .GroupBy(e => e.OccurredUtc.Date)
                .OrderBy(g => g.Key)
                .Select(g => new LinkExperimentDimensionDto(
                    g.Key.ToString("yyyy-MM-dd"),
                    g.LongCount(),
                    g.Where(e => !string.IsNullOrEmpty(e.VisitorKey)).Select(e => e.VisitorKey!).Distinct().LongCount()))
                .ToList());
    }

    private async Task<List<string>> ValidateRequestAsync(LinkRecord link, SaveLinkExperimentRequest request, CancellationToken cancellationToken)
    {
        var errors = new List<string>();
        var name = request.Name?.Trim() ?? string.Empty;
        if (name.Length is 0 or > 128 || name.Any(char.IsControl))
            errors.Add("Experiment name must be between 1 and 128 characters.");
        if (request.Description is { Length: > 1000 })
            errors.Add("Description must be at most 1000 characters.");
        if (request.StartUtc.HasValue && request.EndUtc.HasValue && request.EndUtc <= request.StartUtc)
            errors.Add("EndUtc must be greater than StartUtc.");
        var variants = request.Variants ?? [];
        if (variants.Count is < 2 or > 10)
            errors.Add("Experiment must have between 2 and 10 variants.");
        var destinationIds = await db.LinkDestinations.AsNoTracking()
            .Where(d => d.LinkId == link.Id).Select(d => d.Id).ToListAsync(cancellationToken);
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var controlCount = 0;
        foreach (var variant in variants)
        {
            var variantName = variant.Name?.Trim() ?? string.Empty;
            if (variantName.Length is 0 or > 128 || variantName.Any(char.IsControl))
                errors.Add("Variant name must be between 1 and 128 characters.");
            else if (!names.Add(variantName))
                errors.Add($"Variant name '{variantName}' is duplicated.");
            if (!destinationIds.Contains(variant.DestinationId))
                errors.Add($"Variant destination '{variant.DestinationId}' does not belong to this link.");
            if (variant.Weight is < 1 or > 1_000_000)
                errors.Add("Variant weight must be between 1 and 1000000.");
            if (variant.IsControl) controlCount++;
        }
        if (variants.Count >= 2 && controlCount != 1)
            errors.Add("Exactly one variant must be marked as the control group.");
        return errors;
    }

    private async Task<LinkExperimentRecord> LoadExperimentAsync(
        LinkAccessContext access, Guid linkId, Guid experimentId, bool tracking, CancellationToken cancellationToken)
    {
        var query = db.LinkExperiments.Include(e => e.Variants)
            .Where(e => e.LinkId == linkId && e.Id == experimentId && e.EnvironmentId == access.EnvironmentId);
        if (!tracking) query = query.AsNoTracking();
        return await query.FirstOrDefaultAsync(cancellationToken)
               ?? throw new LinkNotFoundException("Experiment was not found.");
    }

    private async Task<LinkRecord> FindLinkAsync(LinkAccessContext access, Guid linkId, CancellationToken cancellationToken)
    {
        await tenants.EnsureEnvironmentAsync(access.EnvironmentId, cancellationToken);
        return await tenants.ScopeLinks(db.Links, access)
                   .FirstOrDefaultAsync(l => l.Id == linkId && l.DeletedUtc == null, cancellationToken)
               ?? throw new LinkNotFoundException("Link was not found.");
    }

    private async Task InvalidateAsync(Guid environmentId, CancellationToken cancellationToken)
    {
        if (cache is { Enabled: true }) await cache.InvalidateEnvironmentAsync(environmentId, cancellationToken);
    }

    private static bool IsSuccess(string outcome) =>
        string.Equals(outcome, "Redirected", StringComparison.OrdinalIgnoreCase) ||
        string.Equals(outcome, "UsageConsumed", StringComparison.OrdinalIgnoreCase);

    public string CurrentEtag(LinkExperimentRecord row) =>
        LinkEtag.Format(LinkEtag.Compute(row.RowVersion, row.UpdatedUtc, row.Id));

    private LinkExperimentDto Map(LinkExperimentRecord row) =>
        new(row.Id, row.LinkId, row.EnvironmentId, row.TenantId, row.Name, row.Description, row.Status, row.Metric,
            row.StartUtc, row.EndUtc, row.WinnerVariantId, row.Salt,
            row.Variants.OrderBy(v => v.IsControl ? 0 : 1).ThenBy(v => v.Id)
                .Select(v => new LinkExperimentVariantDto(v.Id, v.Name, v.DestinationId, v.Weight, v.IsControl, v.IsEnabled))
                .ToList(),
            row.CreatedUtc, row.CreatedBy, row.UpdatedUtc, row.UpdatedBy, CurrentEtag(row));
}
