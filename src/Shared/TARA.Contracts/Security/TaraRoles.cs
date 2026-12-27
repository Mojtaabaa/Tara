namespace TARA.Contracts.Security;

public static class TaraRoles
{
    public const string Admin = "Admin";
    public const string Viewer = "Viewer";
    public const string TenantOperator = "TenantOperator";
    public const string Node = "Node";
    public const string LinkAdministrator = "LinkAdministrator";
    public const string LinkManager = "LinkManager";
    public const string LinkCreator = "LinkCreator";
    public const string LinkAnalyst = "LinkAnalyst";
    public const string LinkViewer = "LinkViewer";
}

public static class TaraPolicies
{
    public const string Viewer = "TaraViewer";
    public const string Admin = "TaraAdmin";
    public const string TenantGateway = "TaraTenantGateway";
    public const string Node = "TaraNode";
}
