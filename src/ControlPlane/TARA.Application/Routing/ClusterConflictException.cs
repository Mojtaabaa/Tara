namespace TARA.Application.Routing;

public sealed class ClusterConflictException(string message) : Exception(message);