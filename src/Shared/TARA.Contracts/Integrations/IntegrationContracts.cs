namespace TARA.Contracts.Integrations;

public sealed record IntegrationsStatusDto(
    bool RabbitMqEnabled,
    bool RabbitMqReachable,
    string PublishMode,
    int OutboxPending,
    int OutboxFailed,
    long OutboxSentLast24Hours);