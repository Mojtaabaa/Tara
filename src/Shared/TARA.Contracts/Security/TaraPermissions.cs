namespace TARA.Contracts.Security;

public static class LinkPermissions
{
    public const string View = "links.view";
    public const string Create = "links.create";
    public const string Update = "links.update";
    public const string Delete = "links.delete";
    public const string Restore = "links.restore";
    public const string Enable = "links.enable";
    public const string Disable = "links.disable";
    public const string BulkManage = "links.bulk.manage";
    public const string DomainsView = "links.domains.view";
    public const string DomainsManage = "links.domains.manage";
    public const string DomainsVerify = "links.domains.verify";
    public const string AnalyticsView = "links.analytics.view";
    public const string AnalyticsExport = "links.analytics.export";
    public const string QrCodeGenerate = "links.qrcode.generate";
    public const string RoutingView = "links.routing.view";
    public const string RoutingManage = "links.routing.manage";
    public const string RoutingPublish = "links.routing.publish";
    public const string ExperimentsManage = "links.experiments.manage";
    public const string CampaignsManage = "links.campaigns.manage";
    public const string SecurityManage = "links.security.manage";
    public const string TenantsManage = "links.tenants.manage";
    public const string IntegrationsManage = "links.integrations.manage";
    public const string WebhooksManage = "links.webhooks.manage";
    public const string SettingsManage = "links.settings.manage";
    public const string AuditView = "links.audit.view";
    public const string Purge = "links.purge";
}

public static class LinkPolicies
{
    public const string View = "TaraLinkView";
    public const string Create = "TaraLinkCreate";
    public const string Update = "TaraLinkUpdate";
    public const string Delete = "TaraLinkDelete";
    public const string Restore = "TaraLinkRestore";
    public const string Enable = "TaraLinkEnable";
    public const string Disable = "TaraLinkDisable";
    public const string Bulk = "TaraLinkBulk";
    public const string DomainsView = "TaraLinkDomainsView";
    public const string DomainsManage = "TaraLinkDomainsManage";
    public const string DomainsVerify = "TaraLinkDomainsVerify";
    public const string AnalyticsView = "TaraLinkAnalyticsView";
    public const string AnalyticsExport = "TaraLinkAnalyticsExport";
    public const string QrCode = "TaraLinkQrCode";
    public const string SettingsManage = "TaraLinkSettingsManage";
    public const string Purge = "TaraLinkPurge";
    public const string SecurityManage = "TaraLinkSecurityManage";
    public const string RoutingView = "TaraLinkRoutingView";
    public const string RoutingManage = "TaraLinkRoutingManage";
    public const string RoutingPublish = "TaraLinkRoutingPublish";
    public const string CampaignsManage = "TaraLinkCampaignsManage";
    public const string ExperimentsManage = "TaraLinkExperimentsManage";
    public const string TenantsManage = "TaraLinkTenantsManage";
    public const string IntegrationsManage = "TaraLinkIntegrationsManage";
    public const string WebhooksManage = "TaraLinkWebhooksManage";
}

public static class LinkPermissionCatalog
{
    public static readonly IReadOnlyList<string> All =
    [
        LinkPermissions.View, LinkPermissions.Create, LinkPermissions.Update, LinkPermissions.Delete,
        LinkPermissions.Restore, LinkPermissions.Enable, LinkPermissions.Disable, LinkPermissions.BulkManage,
        LinkPermissions.DomainsView, LinkPermissions.DomainsManage, LinkPermissions.DomainsVerify,
        LinkPermissions.AnalyticsView, LinkPermissions.AnalyticsExport, LinkPermissions.QrCodeGenerate,
        LinkPermissions.RoutingView, LinkPermissions.RoutingManage, LinkPermissions.RoutingPublish,
        LinkPermissions.ExperimentsManage, LinkPermissions.CampaignsManage, LinkPermissions.SecurityManage,
        LinkPermissions.TenantsManage, LinkPermissions.IntegrationsManage, LinkPermissions.WebhooksManage,
        LinkPermissions.SettingsManage, LinkPermissions.AuditView, LinkPermissions.Purge,
    ];

    private static readonly string[] ViewerPermissions =
    [
        LinkPermissions.View, LinkPermissions.DomainsView, LinkPermissions.AnalyticsView,
        LinkPermissions.RoutingView, LinkPermissions.AuditView,
    ];

    private static readonly string[] TenantOperatorPermissions =
    [
        LinkPermissions.View, LinkPermissions.Create, LinkPermissions.Update, LinkPermissions.Delete,
        LinkPermissions.Restore, LinkPermissions.Enable, LinkPermissions.Disable, LinkPermissions.BulkManage,
        LinkPermissions.DomainsView, LinkPermissions.DomainsManage, LinkPermissions.AnalyticsView,
        LinkPermissions.RoutingView, LinkPermissions.WebhooksManage, LinkPermissions.AuditView,
    ];

    private static readonly string[] LinkManagerPermissions =
    [
        LinkPermissions.View, LinkPermissions.Create, LinkPermissions.Update, LinkPermissions.Delete,
        LinkPermissions.Restore, LinkPermissions.Enable, LinkPermissions.Disable, LinkPermissions.BulkManage,
        LinkPermissions.DomainsView, LinkPermissions.DomainsManage, LinkPermissions.DomainsVerify,
        LinkPermissions.AnalyticsView, LinkPermissions.AnalyticsExport, LinkPermissions.QrCodeGenerate,
        LinkPermissions.RoutingView, LinkPermissions.RoutingManage, LinkPermissions.RoutingPublish,
        LinkPermissions.ExperimentsManage, LinkPermissions.CampaignsManage, LinkPermissions.SecurityManage,
        LinkPermissions.WebhooksManage, LinkPermissions.SettingsManage, LinkPermissions.AuditView,
    ];

    private static readonly string[] LinkCreatorPermissions =
    [
        LinkPermissions.View, LinkPermissions.Create, LinkPermissions.Update, LinkPermissions.Enable,
        LinkPermissions.Disable, LinkPermissions.DomainsView, LinkPermissions.AnalyticsView,
        LinkPermissions.QrCodeGenerate,
    ];

    private static readonly string[] LinkAnalystPermissions =
    [
        LinkPermissions.View, LinkPermissions.DomainsView, LinkPermissions.AnalyticsView,
        LinkPermissions.AnalyticsExport, LinkPermissions.QrCodeGenerate, LinkPermissions.RoutingView,
    ];

    public static IReadOnlyList<string> PermissionsForRole(string? role)
    {
        if (string.IsNullOrWhiteSpace(role))
            return [];

        if (string.Equals(role, TaraRoles.Admin, StringComparison.OrdinalIgnoreCase))
            return All;
        if (string.Equals(role, TaraRoles.Viewer, StringComparison.OrdinalIgnoreCase))
            return ViewerPermissions;
        if (string.Equals(role, TaraRoles.TenantOperator, StringComparison.OrdinalIgnoreCase))
            return TenantOperatorPermissions;
        if (string.Equals(role, TaraRoles.LinkAdministrator, StringComparison.OrdinalIgnoreCase))
            return All;
        if (string.Equals(role, TaraRoles.LinkManager, StringComparison.OrdinalIgnoreCase))
            return LinkManagerPermissions;
        if (string.Equals(role, TaraRoles.LinkCreator, StringComparison.OrdinalIgnoreCase))
            return LinkCreatorPermissions;
        if (string.Equals(role, TaraRoles.LinkAnalyst, StringComparison.OrdinalIgnoreCase))
            return LinkAnalystPermissions;
        if (string.Equals(role, TaraRoles.LinkViewer, StringComparison.OrdinalIgnoreCase))
            return ViewerPermissions;
        return [];
    }

    public static IReadOnlyList<string> ExpandRoles(IEnumerable<string> roles)
    {
        var set = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var role in roles)
        {
            foreach (var permission in PermissionsForRole(role))
                set.Add(permission);
        }

        return set.OrderBy(x => x, StringComparer.Ordinal).ToList();
    }
}
