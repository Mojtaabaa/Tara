using Microsoft.EntityFrameworkCore;
using TARA.Persistence.Entities;

namespace TARA.Persistence;

public sealed class TaraDbContext(DbContextOptions<TaraDbContext> options) : DbContext(options)
{
    public DbSet<EnvironmentRecord> Environments => Set<EnvironmentRecord>();
    public DbSet<ClusterRecord> Clusters => Set<ClusterRecord>();
    public DbSet<DestinationRecord> Destinations => Set<DestinationRecord>();
    public DbSet<RouteRecord> Routes => Set<RouteRecord>();
    public DbSet<ConfigurationVersionRecord> ConfigurationVersions => Set<ConfigurationVersionRecord>();
    public DbSet<EnvironmentStateRecord> EnvironmentStates => Set<EnvironmentStateRecord>();
    public DbSet<AuditLogRecord> AuditLogs => Set<AuditLogRecord>();
    public DbSet<ErrorLogRecord> ErrorLogs => Set<ErrorLogRecord>();
    public DbSet<ActivityLogRecord> ActivityLogs => Set<ActivityLogRecord>();
    public DbSet<AnalyticsRollupRecord> AnalyticsRollups => Set<AnalyticsRollupRecord>();
    public DbSet<ProxyNodeRecord> ProxyNodes => Set<ProxyNodeRecord>();
    public DbSet<NodeConfigurationStateRecord> NodeConfigurationStates => Set<NodeConfigurationStateRecord>();
    public DbSet<NodeDestinationHealthRecord> NodeDestinationHealthRecords => Set<NodeDestinationHealthRecord>();
    public DbSet<TenantRecord> Tenants => Set<TenantRecord>();
    public DbSet<SecurityPolicyRecord> SecurityPolicies => Set<SecurityPolicyRecord>();
    public DbSet<TrafficPolicyRecord> TrafficPolicies => Set<TrafficPolicyRecord>();
    public DbSet<GatewayApiKeyRecord> GatewayApiKeys => Set<GatewayApiKeyRecord>();
    public DbSet<OutboxRecord> Outbox => Set<OutboxRecord>();
    public DbSet<RevokedJwtRecord> RevokedJwts => Set<RevokedJwtRecord>();
    public DbSet<ReleasePolicyRecord> ReleasePolicies => Set<ReleasePolicyRecord>();
    public DbSet<PublishApprovalRecord> PublishApprovals => Set<PublishApprovalRecord>();
    public DbSet<IntelligenceSettingsRecord> IntelligenceSettings => Set<IntelligenceSettingsRecord>();
    public DbSet<IntelligenceOverrideRecord> IntelligenceOverrides => Set<IntelligenceOverrideRecord>();
    public DbSet<RemedialActionRecord> RemedialActions => Set<RemedialActionRecord>();
    public DbSet<MaintenanceWindowRecord> MaintenanceWindows => Set<MaintenanceWindowRecord>();
    public DbSet<LinkEnvironmentSettingsRecord> LinkSettings => Set<LinkEnvironmentSettingsRecord>();
    public DbSet<LinkDomainRecord> LinkDomains => Set<LinkDomainRecord>();
    public DbSet<LinkDomainVerificationRecord> LinkDomainVerifications => Set<LinkDomainVerificationRecord>();
    public DbSet<LinkRecord> Links => Set<LinkRecord>();
    public DbSet<LinkDestinationRecord> LinkDestinations => Set<LinkDestinationRecord>();
    public DbSet<LinkCategoryRecord> LinkCategories => Set<LinkCategoryRecord>();
    public DbSet<LinkTagRecord> LinkTags => Set<LinkTagRecord>();
    public DbSet<LinkTagMappingRecord> LinkTagMappings => Set<LinkTagMappingRecord>();
    public DbSet<LinkTenantPolicyRecord> LinkTenantPolicies => Set<LinkTenantPolicyRecord>();
    public DbSet<LinkClickEventRecord> LinkClickEvents => Set<LinkClickEventRecord>();
    public DbSet<LinkIdempotencyKeyRecord> LinkIdempotencyKeys => Set<LinkIdempotencyKeyRecord>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<EnvironmentRecord>(b =>
        {
            b.ToTable("Environments", "config");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.HasIndex(x => x.Name).IsUnique();
        });

        modelBuilder.Entity<ClusterRecord>(b =>
        {
            b.ToTable("Clusters", "config");
            b.HasKey(x => x.Id);
            b.Property(x => x.ClusterId).HasMaxLength(64).IsRequired();
            b.Property(x => x.LoadBalancingPolicy).HasMaxLength(32).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.ClusterId }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany(x => x.Clusters)
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<DestinationRecord>(b =>
        {
            b.ToTable("Destinations", "config");
            b.HasKey(x => x.Id);
            b.Property(x => x.DestinationId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Address).HasMaxLength(2048).IsRequired();
            b.HasIndex(x => new { x.ClusterRecordId, x.DestinationId }).IsUnique();
            b.HasOne(x => x.Cluster)
                .WithMany(x => x.Destinations)
                .HasForeignKey(x => x.ClusterRecordId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RouteRecord>(b =>
        {
            b.ToTable("Routes", "config");
            b.HasKey(x => x.Id);
            b.Property(x => x.RouteId).HasMaxLength(64).IsRequired();
            b.Property(x => x.ClusterId).HasMaxLength(64).IsRequired();
            b.Property(x => x.MatchPath).HasMaxLength(512).IsRequired();
            b.Property(x => x.MatchHostsJson).HasMaxLength(2000);
            b.Property(x => x.Order).HasDefaultValue(0);
            b.Property(x => x.TransformsJson).HasColumnType("nvarchar(max)");
            b.HasIndex(x => new { x.EnvironmentId, x.RouteId }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany(x => x.Routes)
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ConfigurationVersionRecord>(b =>
        {
            b.ToTable("ConfigurationVersions", "config");
            b.HasKey(x => x.Id);
            b.Property(x => x.Sha256).HasMaxLength(64).IsRequired();
            b.Property(x => x.PayloadJson).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.VersionNumber }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<EnvironmentStateRecord>(b =>
        {
            b.ToTable("EnvironmentStates", "config");
            b.HasKey(x => x.EnvironmentId);
            b.Property(x => x.ActiveSha256).HasMaxLength(64).IsRequired();
            b.HasOne(x => x.Environment)
                .WithOne()
                .HasForeignKey<EnvironmentStateRecord>(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<AuditLogRecord>(b =>
        {
            b.ToTable("AuditLogs", "audit");
            b.HasKey(x => x.Id);
            b.Property(x => x.Actor).HasMaxLength(128).IsRequired();
            b.Property(x => x.Action).HasMaxLength(256).IsRequired();
            b.Property(x => x.TargetId).HasMaxLength(128);
            b.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
            b.Property(x => x.TraceId).HasMaxLength(64);
            b.HasIndex(x => x.AtUtc);
            b.HasIndex(x => x.Actor);
        });

        modelBuilder.Entity<ErrorLogRecord>(b =>
        {
            b.ToTable("ErrorLogs", "ops");
            b.HasKey(x => x.Id);
            b.Property(x => x.PublicId).IsRequired();
            b.HasIndex(x => x.PublicId).IsUnique();
            b.Property(x => x.Message).HasMaxLength(2000).IsRequired();
            b.Property(x => x.ExceptionType).HasMaxLength(256);
            b.Property(x => x.RequestPath).HasMaxLength(512);
            b.Property(x => x.HttpMethod).HasMaxLength(16);
            b.Property(x => x.UserName).HasMaxLength(128);
            b.Property(x => x.TraceId).HasMaxLength(64);
            b.HasIndex(x => x.AtUtc);
        });

        modelBuilder.Entity<ActivityLogRecord>(b =>
        {
            b.ToTable("ActivityLogs", "audit");
            b.HasKey(x => x.Id);
            b.Property(x => x.Actor).HasMaxLength(128).IsRequired();
            b.Property(x => x.Action).HasMaxLength(256).IsRequired();
            b.Property(x => x.ResourceType).HasMaxLength(64);
            b.Property(x => x.ResourceId).HasMaxLength(128);
            b.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
            b.Property(x => x.TraceId).HasMaxLength(64);
            b.HasIndex(x => x.AtUtc);
            b.HasIndex(x => x.Actor);
        });

        modelBuilder.Entity<ProxyNodeRecord>(b =>
        {
            b.ToTable("ProxyNodes", "ops");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.ReportedState).HasMaxLength(16).IsRequired();
            b.Property(x => x.ClientCertificateThumbprint).HasMaxLength(64);
            b.HasIndex(x => new { x.EnvironmentId, x.Name }).IsUnique();
            b.HasIndex(x => x.ClientCertificateThumbprint)
                .IsUnique()
                .HasFilter("[ClientCertificateThumbprint] IS NOT NULL");
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NodeConfigurationStateRecord>(b =>
        {
            b.ToTable("NodeConfigurationStates", "ops");
            b.HasKey(x => new { x.NodeId, x.VersionNumber });
            b.Property(x => x.State).HasMaxLength(16).IsRequired();
            b.Property(x => x.ErrorCode).HasMaxLength(64);
            b.HasOne(x => x.Node)
                .WithMany(x => x.ConfigurationStates)
                .HasForeignKey(x => x.NodeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<NodeDestinationHealthRecord>(b =>
        {
            b.ToTable("NodeDestinationHealth", "ops");
            b.HasKey(x => new { x.NodeId, x.ClusterId, x.DestinationId });
            b.Property(x => x.ClusterId).HasMaxLength(64).IsRequired();
            b.Property(x => x.DestinationId).HasMaxLength(64).IsRequired();
            b.Property(x => x.Status).HasMaxLength(16).IsRequired();
            b.HasIndex(x => new { x.ClusterId, x.DestinationId });
            b.HasOne(x => x.Node)
                .WithMany()
                .HasForeignKey(x => x.NodeId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TenantRecord>(b =>
        {
            b.ToTable("Tenants", "gateway");
            b.HasKey(x => x.Id);
            b.Property(x => x.ExternalKey).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.ExternalKey }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<SecurityPolicyRecord>(b =>
        {
            b.ToTable("SecurityPolicies", "gateway");
            b.HasKey(x => x.Id);
            b.Property(x => x.RouteId).HasMaxLength(64);
            b.Property(x => x.PolicyJson).IsRequired();
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.EnvironmentId, x.RouteId }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<TrafficPolicyRecord>(b =>
        {
            b.ToTable("TrafficPolicies", "gateway");
            b.HasKey(x => x.Id);
            b.Property(x => x.RouteId).HasMaxLength(64);
            b.Property(x => x.PolicyJson).IsRequired();
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tenant)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<GatewayApiKeyRecord>(b =>
        {
            b.ToTable("ApiKeys", "gateway");
            b.HasKey(x => x.Id);
            b.Property(x => x.KeyHash).HasMaxLength(64).IsRequired();
            b.Property(x => x.Prefix).HasMaxLength(12).IsRequired();
            b.Property(x => x.Label).HasMaxLength(64);
            b.HasIndex(x => x.KeyHash).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tenant)
                .WithMany()
                .HasForeignKey(x => x.TenantId)
                .OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<AnalyticsRollupRecord>(b =>
        {
            b.ToTable("AnalyticsRollups", "ops");
            b.HasKey(x => x.Id);
            b.HasIndex(x => new { x.EnvironmentId, x.BucketStartUtc });
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<OutboxRecord>(b =>
        {
            b.ToTable("Outbox", "integrations");
            b.HasKey(x => x.EventId);
            b.Property(x => x.EventType).HasMaxLength(64).IsRequired();
            b.Property(x => x.Payload).IsRequired();
            b.HasIndex(x => x.NextAttemptUtc);
        });

        modelBuilder.Entity<PublishApprovalRecord>(b =>
        {
            b.ToTable("PublishApprovals", "deployment");
            b.HasKey(x => x.Id);
            b.Property(x => x.RequestedBy).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.CreatedUtc });
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<ReleasePolicyRecord>(b =>
        {
            b.ToTable("ReleasePolicies", "deployment");
            b.HasKey(x => x.Id);
            b.Property(x => x.RouteId).HasMaxLength(64).IsRequired();
            b.Property(x => x.CanaryClusterId).HasMaxLength(64).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.RouteId }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<RevokedJwtRecord>(b =>
        {
            b.ToTable("RevokedJwts", "gateway");
            b.HasKey(x => x.Id);
            b.Property(x => x.JwtId).HasMaxLength(64).IsRequired();
            b.Property(x => x.TenantExternalKey).HasMaxLength(128);
            b.HasIndex(x => new { x.EnvironmentId, x.JwtId }).IsUnique();
            b.HasOne(x => x.Environment)
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IntelligenceSettingsRecord>(b =>
        {
            b.ToTable("IntelligenceSettings", "intelligence");
            b.HasKey(x => x.EnvironmentId);
            b.HasOne<EnvironmentRecord>()
                .WithMany()
                .HasForeignKey(x => x.EnvironmentId)
                .OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<IntelligenceOverrideRecord>(b =>
        {
            b.ToTable("IntelligenceOverrides", "intelligence");
            b.HasKey(x => x.Id);
            b.Property(x => x.ClusterId).HasMaxLength(64).IsRequired();
            b.Property(x => x.DestinationId).HasMaxLength(64).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.ClusterId, x.DestinationId });
        });

        modelBuilder.Entity<RemedialActionRecord>(b =>
        {
            b.ToTable("RemedialActions", "intelligence");
            b.HasKey(x => x.Id);
            b.Property(x => x.ActionType).HasMaxLength(64).IsRequired();
            b.Property(x => x.TargetId).HasMaxLength(128).IsRequired();
            b.Property(x => x.Status).HasMaxLength(32).IsRequired();
            b.Property(x => x.RequestedBy).HasMaxLength(128).IsRequired();
            b.Property(x => x.ApprovedBy).HasMaxLength(128);
            b.HasIndex(x => new { x.EnvironmentId, x.CreatedUtc });
        });

        modelBuilder.Entity<MaintenanceWindowRecord>(b =>
        {
            b.ToTable("MaintenanceWindows", "operations");
            b.HasKey(x => x.Id);
            b.Property(x => x.Reason).HasMaxLength(256).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(128).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.StartsUtc, x.EndsUtc });
        });

        modelBuilder.Entity<LinkEnvironmentSettingsRecord>(b =>
        {
            b.ToTable("EnvironmentSettings", "links");
            b.HasKey(x => x.EnvironmentId);
            b.Property(x => x.ReservedSlugsJson).HasMaxLength(4000).IsRequired();
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkDomainRecord>(b =>
        {
            b.ToTable("Domains", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Host).HasMaxLength(253).IsRequired();
            b.Property(x => x.VerificationStatus).HasMaxLength(24).IsRequired();
            b.Property(x => x.VerificationMethod).HasMaxLength(24);
            b.Property(x => x.DnsStatus).HasMaxLength(24).IsRequired();
            b.Property(x => x.HealthStatus).HasMaxLength(16).IsRequired();
            b.Property(x => x.CertificateThumbprint).HasMaxLength(128);
            b.Property(x => x.CreatedBy).HasMaxLength(128).IsRequired();
            b.Property(x => x.UpdatedBy).HasMaxLength(128);
            b.Property(x => x.DeletedBy).HasMaxLength(128);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => x.Host).IsUnique().HasFilter("[DeletedUtc] IS NULL").HasDatabaseName("UX_LinkDomains_ActiveHost");
            b.HasIndex(x => new { x.EnvironmentId, x.TenantId, x.Enabled });
            b.HasIndex(x => new { x.Enabled, x.VerificationStatus });
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<LinkDomainVerificationRecord>(b =>
        {
            b.ToTable("DomainVerifications", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Method).HasMaxLength(24).IsRequired();
            b.Property(x => x.ChallengeToken).HasMaxLength(128).IsRequired();
            b.Property(x => x.RecordName).HasMaxLength(253).IsRequired();
            b.Property(x => x.Status).HasMaxLength(16).IsRequired();
            b.Property(x => x.VerifiedBy).HasMaxLength(128);
            b.Property(x => x.Evidence).HasMaxLength(1000);
            b.HasIndex(x => new { x.DomainId, x.Status, x.ExpiresUtc });
            b.HasOne(x => x.Domain).WithMany().HasForeignKey(x => x.DomainId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkRecord>(b =>
        {
            b.ToTable("Links", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Slug).HasMaxLength(64).IsRequired();
            b.Property(x => x.Title).HasMaxLength(256).IsRequired();
            b.Property(x => x.Description).HasMaxLength(2000);
            b.Property(x => x.QueryPolicyJson).HasMaxLength(8000).IsRequired();
            b.Property(x => x.CreatedBy).HasMaxLength(128).IsRequired();
            b.Property(x => x.UpdatedBy).HasMaxLength(128);
            b.Property(x => x.DeletedBy).HasMaxLength(128);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.DomainId, x.Slug }).IsUnique().HasDatabaseName("UX_Links_Domain_Slug");
            b.HasIndex(x => new { x.EnvironmentId, x.TenantId, x.IsEnabled, x.DeletedUtc });
            b.HasIndex(x => new { x.DomainId, x.DeletedUtc });
            b.HasIndex(x => x.CategoryId);
            b.HasIndex(x => x.ValidUntilUtc);
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tenant).WithMany().HasForeignKey(x => x.TenantId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne(x => x.Domain).WithMany().HasForeignKey(x => x.DomainId).OnDelete(DeleteBehavior.NoAction);
            b.HasOne(x => x.Category).WithMany().HasForeignKey(x => x.CategoryId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<LinkDestinationRecord>(b =>
        {
            b.ToTable("Destinations", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Url).HasMaxLength(2048).IsRequired();
            b.Property(x => x.Label).HasMaxLength(128);
            b.Property(x => x.HealthPolicy).HasMaxLength(32);
            b.Property(x => x.CreatedBy).HasMaxLength(128).IsRequired();
            b.Property(x => x.UpdatedBy).HasMaxLength(128);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.LinkId, x.IsEnabled, x.Priority });
            b.HasOne(x => x.Link).WithMany(x => x.Destinations).HasForeignKey(x => x.LinkId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkCategoryRecord>(b =>
        {
            b.ToTable("Categories", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(128).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(128).IsRequired();
            b.Property(x => x.Description).HasMaxLength(512);
            b.Property(x => x.DeletedBy).HasMaxLength(128);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.EnvironmentId, x.TenantId, x.NormalizedName })
                .IsUnique()
                .HasFilter("[DeletedUtc] IS NULL")
                .HasDatabaseName("UX_LinkCategories_ActiveName");
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkTagRecord>(b =>
        {
            b.ToTable("Tags", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Name).HasMaxLength(64).IsRequired();
            b.Property(x => x.NormalizedName).HasMaxLength(64).IsRequired();
            b.Property(x => x.Color).HasMaxLength(16);
            b.HasIndex(x => new { x.EnvironmentId, x.TenantId, x.NormalizedName }).IsUnique();
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkTagMappingRecord>(b =>
        {
            b.ToTable("TagMappings", "links");
            b.HasKey(x => new { x.LinkId, x.TagId });
            b.HasOne(x => x.Link).WithMany(x => x.TagMappings).HasForeignKey(x => x.LinkId).OnDelete(DeleteBehavior.Cascade);
            b.HasOne(x => x.Tag).WithMany().HasForeignKey(x => x.TagId).OnDelete(DeleteBehavior.NoAction);
        });

        modelBuilder.Entity<LinkTenantPolicyRecord>(b =>
        {
            b.ToTable("TenantPolicies", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.AllowedDestinationDomainsJson).HasMaxLength(4000);
            b.Property(x => x.AllowedPrivateCidrsJson).HasMaxLength(4000);
            b.Property(x => x.ReservedSlugsJson).HasMaxLength(4000);
            b.Property(x => x.BlockedDomainsJson).HasMaxLength(4000);
            b.Property(x => x.RowVersion).IsRowVersion();
            b.HasIndex(x => new { x.EnvironmentId, x.TenantId }).IsUnique();
            b.HasOne(x => x.Environment).WithMany().HasForeignKey(x => x.EnvironmentId).OnDelete(DeleteBehavior.Cascade);
        });

        modelBuilder.Entity<LinkClickEventRecord>(b =>
        {
            b.ToTable("ClickEvents", "links");
            b.HasKey(x => x.EventId);
            b.Property(x => x.Outcome).HasMaxLength(32).IsRequired();
            b.Property(x => x.VisitorKey).HasMaxLength(64);
            b.Property(x => x.ReferrerHost).HasMaxLength(256);
            b.HasIndex(x => new { x.EnvironmentId, x.OccurredUtc });
            b.HasIndex(x => new { x.LinkId, x.OccurredUtc });
            b.HasIndex(x => new { x.TenantId, x.OccurredUtc });
        });

        modelBuilder.Entity<LinkIdempotencyKeyRecord>(b =>
        {
            b.ToTable("IdempotencyKeys", "links");
            b.HasKey(x => x.Id);
            b.Property(x => x.Scope).HasMaxLength(128).IsRequired();
            b.Property(x => x.Key).HasMaxLength(128).IsRequired();
            b.Property(x => x.RequestHash).HasMaxLength(64).IsRequired();
            b.Property(x => x.ResponseJson).IsRequired();
            b.HasIndex(x => new { x.EnvironmentId, x.Scope, x.Key }).IsUnique();
            b.HasIndex(x => x.ExpiresUtc);
        });
    }
}