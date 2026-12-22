namespace TARA.Contracts.Security;

public static class TaraRoles
{
    public const string Admin = "Admin";
    public const string Viewer = "Viewer";
    public const string TenantOperator = "TenantOperator";
    public const string Node = "Node";
}

public static class TaraPolicies
{
    public const string Viewer = "TaraViewer";
    public const string Admin = "TaraAdmin";
    public const string TenantGateway = "TaraTenantGateway";
    public const string Node = "TaraNode";
}