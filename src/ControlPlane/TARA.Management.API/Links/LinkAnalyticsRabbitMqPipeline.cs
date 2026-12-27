using System.Text;
using System.Text.Json;
using System.Threading.Channels;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using RabbitMQ.Client;
using TARA.Contracts.Links;
using TARA.Persistence;
using TARA.Persistence.Entities;
using TARA.Persistence.Links;

namespace TARA.Management.API.Links;

public sealed class LinkAnalyticsRabbitMqOptions
{
    public const string SectionName = "Tara:Link:Analytics:RabbitMq";
    public bool Enabled { get; set; }
    public string Exchange { get; set; } = "tara.events";
    public string ExchangeType { get; set; } = "topic";
    public string RoutingKey { get; set; } = "tara.link.analytics";
    public string Queue { get; set; } = "tara.link.analytics.ingest";
    public string DeadLetterQueue { get; set; } = "tara.link.analytics.dlq";
    public int MaxRetries { get; set; } = 3;
    public int QueueCapacity { get; set; } = 5000;
    public bool FallbackToLocal { get; set; } = true;
    public int RetryBackoffMs { get; set; } = 200;
    public bool SslEnabled { get; set; }
    public string? SslServerName { get; set; }
}

public sealed record LinkAnalyticsBrokerMessage(string MessageId, string Payload, int RetryCount);

public interface ILinkAnalyticsBroker
{
    bool IsEnabled { get; }
    Task<bool> PublishAsync(string messageId, string payload, CancellationToken cancellationToken);
    Task<LinkAnalyticsBrokerMessage?> TryReceiveAsync(CancellationToken cancellationToken);
    Task AckAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken);
    Task RetryAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken);
    Task DeadLetterAsync(LinkAnalyticsBrokerMessage message, string reason, CancellationToken cancellationToken);
}

public sealed class LinkAnalyticsPipelineMetrics
{
    private long _enqueued;
    private long _queueDropped;
    private long _published;
    private long _publishFailed;
    private long _consumed;
    private long _consumerRetried;
    private long _deadLettered;
    private long _fallbackLocal;

    public long Enqueued => Interlocked.Read(ref _enqueued);
    public long QueueDropped => Interlocked.Read(ref _queueDropped);
    public long Published => Interlocked.Read(ref _published);
    public long PublishFailed => Interlocked.Read(ref _publishFailed);
    public long Consumed => Interlocked.Read(ref _consumed);
    public long ConsumerRetried => Interlocked.Read(ref _consumerRetried);
    public long DeadLettered => Interlocked.Read(ref _deadLettered);
    public long FallbackLocal => Interlocked.Read(ref _fallbackLocal);
    public long EventLoss => Interlocked.Read(ref _queueDropped) + Interlocked.Read(ref _deadLettered);

    public void IncEnqueued() => Interlocked.Increment(ref _enqueued);
    public void AddQueueDropped(int count) => Interlocked.Add(ref _queueDropped, count);
    public void IncPublished() => Interlocked.Increment(ref _published);
    public void IncPublishFailed() => Interlocked.Increment(ref _publishFailed);
    public void IncConsumed() => Interlocked.Increment(ref _consumed);
    public void IncConsumerRetried() => Interlocked.Increment(ref _consumerRetried);
    public void IncDeadLettered() => Interlocked.Increment(ref _deadLettered);
    public void IncFallbackLocal() => Interlocked.Increment(ref _fallbackLocal);
}

/// <summary>
/// Bounded analytics ingestion pipeline. HTTP ingestion enqueues batches; the publisher sends to RabbitMQ
/// (with retry/DLQ/fallback) while the consumer ingests idempotently using SQL EventId dedup. Redirects never depend on it.
/// </summary>
public sealed class LinkAnalyticsPipeline(
    IOptions<LinkAnalyticsRabbitMqOptions> options,
    ILinkAnalyticsBroker broker,
    LinkAnalyticsPipelineMetrics metrics,
    IServiceScopeFactory scopeFactory,
    ILogger<LinkAnalyticsPipeline> logger)
{
    private static readonly JsonSerializerOptions JsonOptions = new(JsonSerializerDefaults.Web);
    private readonly Channel<LinkAnalyticsIngestRequest> _queue = Channel.CreateBounded<LinkAnalyticsIngestRequest>(
        new BoundedChannelOptions(Math.Clamp(options.Value.QueueCapacity, 10, 100_000))
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });

    public LinkAnalyticsPipelineMetrics Metrics => metrics;

    public bool TryEnqueue(LinkAnalyticsIngestRequest request, out int accepted)
    {
        accepted = 0;
        if (request.Events is null || request.Events.Count == 0)
            return true;
        if (request.Events.Count > 1000)
            throw new LinkValidationException(["At most 1000 events can be ingested per request."]);
        if (!_queue.Writer.TryWrite(request))
        {
            metrics.AddQueueDropped(request.Events.Count);
            return false;
        }

        metrics.IncEnqueued();
        accepted = request.Events.Count;
        return true;
    }

    public async Task<bool> ProcessNextPublishAsync(int waitMs, CancellationToken cancellationToken)
    {
        using var timeout = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        timeout.CancelAfter(Math.Max(1, waitMs));
        LinkAnalyticsIngestRequest request;
        try
        {
            if (!await _queue.Reader.WaitToReadAsync(timeout.Token))
                return false;
            if (!_queue.Reader.TryRead(out request!))
                return false;
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            return false;
        }

        await PublishWithRetryAsync(request, cancellationToken);
        return true;
    }

    public async Task PublishWithRetryAsync(LinkAnalyticsIngestRequest request, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var messageId = Guid.NewGuid().ToString("N");
        var payload = JsonSerializer.Serialize(request, JsonOptions);
        var attempts = Math.Clamp(settings.MaxRetries, 1, 10);
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            if (await broker.PublishAsync(messageId, payload, cancellationToken))
            {
                metrics.IncPublished();
                return;
            }

            if (attempt < attempts)
            {
                try
                {
                    await Task.Delay(Math.Max(10, settings.RetryBackoffMs) * attempt, cancellationToken);
                }
                catch (OperationCanceledException)
                {
                    throw;
                }
            }
        }

        metrics.IncPublishFailed();
        await HandlePublishFailureAsync(messageId, request, payload, cancellationToken);
    }

    private async Task HandlePublishFailureAsync(string messageId, LinkAnalyticsIngestRequest request, string payload, CancellationToken cancellationToken)
    {
        var settings = options.Value;
        var reason = "rabbitmq_publish_failed";
        var fallbackSucceeded = false;
        if (settings.FallbackToLocal)
        {
            try
            {
                await using var scope = scopeFactory.CreateAsyncScope();
                var analytics = scope.ServiceProvider.GetRequiredService<LinkAnalyticsService>();
                await analytics.IngestAsync(request, cancellationToken);
                metrics.IncFallbackLocal();
                fallbackSucceeded = true;
                reason = "rabbitmq_unavailable_local_fallback";
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Local analytics fallback failed for batch {MessageId}.", messageId);
            }
        }

        if (!fallbackSucceeded)
        {
            metrics.IncDeadLettered();
            try
            {
                await broker.DeadLetterAsync(new LinkAnalyticsBrokerMessage(messageId, payload, 0), reason, cancellationToken);
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Broker dead-letter publish failed; persisting dead letter row {MessageId}.", messageId);
            }
        }

        await PersistDeadLetterAsync(messageId, payload, reason, cancellationToken);
    }

    public async Task ProcessConsumedAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken)
    {
        LinkAnalyticsIngestRequest? request;
        try
        {
            request = JsonSerializer.Deserialize<LinkAnalyticsIngestRequest>(message.Payload, JsonOptions);
            if (request?.Events is null)
                throw new JsonException("Events missing.");
        }
        catch (Exception ex)
        {
            metrics.IncDeadLettered();
            await broker.DeadLetterAsync(message, "invalid_payload", cancellationToken);
            await broker.AckAsync(message, cancellationToken);
            await PersistDeadLetterAsync(message.MessageId, message.Payload, "invalid_payload", cancellationToken);
            logger.LogWarning(ex, "Invalid analytics message {MessageId} dead-lettered.", message.MessageId);
            return;
        }

        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var analytics = scope.ServiceProvider.GetRequiredService<LinkAnalyticsService>();
            await analytics.IngestAsync(request, cancellationToken);
            await broker.AckAsync(message, cancellationToken);
            metrics.IncConsumed();
        }
        catch (Exception ex)
        {
            var maxRetries = Math.Clamp(options.Value.MaxRetries, 1, 10);
            if (message.RetryCount < maxRetries)
            {
                await broker.RetryAsync(message, cancellationToken);
                metrics.IncConsumerRetried();
                logger.LogWarning(ex, "Analytics message {MessageId} scheduled for retry {Retry}.", message.MessageId, message.RetryCount + 1);
            }
            else
            {
                await broker.DeadLetterAsync(message, "consume_retries_exhausted", cancellationToken);
                await broker.AckAsync(message, cancellationToken);
                await PersistDeadLetterAsync(message.MessageId, message.Payload, "consume_retries_exhausted", cancellationToken);
                metrics.IncDeadLettered();
            }
        }
    }

    private async Task PersistDeadLetterAsync(string messageId, string payload, string reason, CancellationToken cancellationToken)
    {
        try
        {
            await using var scope = scopeFactory.CreateAsyncScope();
            var db = scope.ServiceProvider.GetRequiredService<TaraDbContext>();
            db.LinkAnalyticsDeadLetters.Add(new LinkAnalyticsDeadLetterRecord
            {
                Id = Guid.NewGuid(),
                Source = $"rabbitmq:{messageId}",
                Reason = reason.Length > 256 ? reason[..256] : reason,
                PayloadJson = payload.Length > 400_000 ? payload[..400_000] : payload,
                Attempts = Math.Clamp(options.Value.MaxRetries, 1, 10),
                CreatedUtc = DateTime.UtcNow,
            });
            await db.SaveChangesAsync(cancellationToken);
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "Unable to persist analytics dead-letter record {MessageId}.", messageId);
        }
    }
}

public sealed class LinkAnalyticsPublishHostedService(
    LinkAnalyticsPipeline pipeline,
    IOptions<LinkAnalyticsRabbitMqOptions> options,
    ILogger<LinkAnalyticsPublishHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                await pipeline.ProcessNextPublishAsync(250, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Analytics publish loop failed.");
                await Task.Delay(500, stoppingToken);
            }
        }
    }
}

public sealed class LinkAnalyticsConsumerHostedService(
    LinkAnalyticsPipeline pipeline,
    ILinkAnalyticsBroker broker,
    IOptions<LinkAnalyticsRabbitMqOptions> options,
    ILogger<LinkAnalyticsConsumerHostedService> logger) : BackgroundService
{
    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        if (!options.Value.Enabled || !broker.IsEnabled)
            return;
        while (!stoppingToken.IsCancellationRequested)
        {
            try
            {
                var message = await broker.TryReceiveAsync(stoppingToken);
                if (message is null)
                {
                    await Task.Delay(250, stoppingToken);
                    continue;
                }

                await pipeline.ProcessConsumedAsync(message, stoppingToken);
            }
            catch (OperationCanceledException) when (stoppingToken.IsCancellationRequested)
            {
                break;
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "Analytics consumer loop failed.");
                await Task.Delay(500, stoppingToken);
            }
        }
    }
}

/// <summary>RabbitMQ broker using the existing TARA RabbitMQ connection settings, auth and optional TLS.</summary>
public sealed class RabbitMqLinkAnalyticsBroker : ILinkAnalyticsBroker, IAsyncDisposable
{
    private readonly SemaphoreSlim _connectGate = new(1, 1);
    private readonly IOptions<LinkAnalyticsRabbitMqOptions> _options;
    private readonly IConfiguration _configuration;
    private readonly ILogger<RabbitMqLinkAnalyticsBroker> _logger;
    private IConnection? _connection;
    private IChannel? _publishChannel;
    private IChannel? _consumeChannel;
    private bool _declared;

    public RabbitMqLinkAnalyticsBroker(
        IOptions<LinkAnalyticsRabbitMqOptions> options,
        IConfiguration configuration,
        ILogger<RabbitMqLinkAnalyticsBroker> logger)
    {
        _options = options;
        _configuration = configuration;
        _logger = logger;
    }

    public bool IsEnabled => _options.Value.Enabled;

    public async Task<bool> PublishAsync(string messageId, string payload, CancellationToken cancellationToken)
    {
        if (!IsEnabled) return false;
        try
        {
            var channel = await EnsureAsync(cancellationToken);
            if (channel is null) return false;
            var props = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = messageId,
            };
            await channel.BasicPublishAsync(
                exchange: _options.Value.Exchange,
                routingKey: _options.Value.RoutingKey,
                mandatory: false,
                basicProperties: props,
                body: Encoding.UTF8.GetBytes(payload),
                cancellationToken: cancellationToken);
            return true;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "RabbitMQ analytics publish failed.");
            await ResetAsync();
            return false;
        }
    }

    public async Task<LinkAnalyticsBrokerMessage?> TryReceiveAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled) return null;
        try
        {
            await EnsureAsync(cancellationToken);
            if (_consumeChannel is null) return null;
            var result = await _consumeChannel.BasicGetAsync(_options.Value.Queue, autoAck: false, cancellationToken: cancellationToken);
            if (result is null) return null;
            _lastDeliveryTag = result.DeliveryTag;
            var payload = Encoding.UTF8.GetString(result.Body.Span);
            var retry = 0;
            if (result.BasicProperties.Headers is not null &&
                result.BasicProperties.Headers.TryGetValue("x-retry", out var raw) && raw is not null)
            {
                var bytes = raw as byte[] ?? Encoding.UTF8.GetBytes(raw.ToString() ?? "0");
                int.TryParse(Encoding.UTF8.GetString(bytes), out retry);
            }

            return new LinkAnalyticsBrokerMessage(
                result.BasicProperties.MessageId ?? Guid.NewGuid().ToString("N"), payload, retry);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "RabbitMQ analytics receive failed.");
            await ResetAsync();
            return null;
        }
    }

    public async Task AckAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken)
    {
        // BasicGetAsync consumers ack by delivery tag; we track the latest tag in a simple map keyed by message id.
        await AckLatestAsync(cancellationToken);
    }

    public async Task RetryAsync(LinkAnalyticsBrokerMessage message, CancellationToken cancellationToken)
    {
        if (_publishChannel is null) return;
        var props = new BasicProperties
        {
            ContentType = "application/json",
            DeliveryMode = DeliveryModes.Persistent,
            MessageId = message.MessageId,
            Headers = new Dictionary<string, object?> { ["x-retry"] = message.RetryCount + 1 },
        };
        await _publishChannel.BasicPublishAsync(
            exchange: "",
            routingKey: _options.Value.Queue,
            mandatory: false,
            basicProperties: props,
            body: Encoding.UTF8.GetBytes(message.Payload),
            cancellationToken: cancellationToken);
        await AckLatestAsync(cancellationToken);
    }

    public async Task DeadLetterAsync(LinkAnalyticsBrokerMessage message, string reason, CancellationToken cancellationToken)
    {
        if (!IsEnabled) return;
        try
        {
            var channel = await EnsureAsync(cancellationToken);
            if (channel is null || _consumeChannel is null) return;
            var props = new BasicProperties
            {
                ContentType = "application/json",
                DeliveryMode = DeliveryModes.Persistent,
                MessageId = message.MessageId,
                Headers = new Dictionary<string, object?>
                {
                    ["x-dead-letter-reason"] = reason,
                    ["x-original-retry"] = message.RetryCount,
                },
            };
            await _consumeChannel.BasicPublishAsync(
                exchange: "",
                routingKey: _options.Value.DeadLetterQueue,
                mandatory: false,
                basicProperties: props,
                body: Encoding.UTF8.GetBytes(message.Payload),
                cancellationToken: cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "RabbitMQ analytics dead-letter publish failed.");
        }
    }

    private ulong _lastDeliveryTag;

    private async Task AckLatestAsync(CancellationToken cancellationToken)
    {
        if (_consumeChannel is null) return;
        var tag = Interlocked.Exchange(ref _lastDeliveryTag, 0);
        if (tag != 0)
            await _consumeChannel.BasicAckAsync(tag, multiple: false, cancellationToken: cancellationToken);
    }

    private async Task<IChannel?> EnsureAsync(CancellationToken cancellationToken)
    {
        if (_connection is { IsOpen: true } && _publishChannel is { IsOpen: true } && _consumeChannel is { IsOpen: true } && _declared)
            return _publishChannel;

        await _connectGate.WaitAsync(cancellationToken);
        try
        {
            if (_connection is { IsOpen: true } && _publishChannel is { IsOpen: true } && _consumeChannel is { IsOpen: true } && _declared)
                return _publishChannel;

            await ResetCoreAsync();
            var factory = new ConnectionFactory
            {
                HostName = _configuration["Tara:Integrations:RabbitMq:HostName"] ?? "localhost",
                Port = _configuration.GetValue("Tara:Integrations:RabbitMq:Port", 5672),
                UserName = _configuration["Tara:Integrations:RabbitMq:UserName"] ?? "guest",
                Password = _configuration["Tara:Integrations:RabbitMq:Password"] ?? "guest",
                VirtualHost = _configuration["Tara:Integrations:RabbitMq:VirtualHost"] ?? "/",
                RequestedConnectionTimeout = TimeSpan.FromSeconds(3),
            };
            if (_options.Value.SslEnabled)
            {
                factory.Ssl = new SslOption
                {
                    Enabled = true,
                    ServerName = _options.Value.SslServerName ?? factory.HostName,
                };
            }

            _connection = await factory.CreateConnectionAsync("TARA-Link-Analytics", cancellationToken);
            _publishChannel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            _consumeChannel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
            await _publishChannel.ExchangeDeclareAsync(
                _options.Value.Exchange, _options.Value.ExchangeType, durable: true, autoDelete: false,
                cancellationToken: cancellationToken);
            await _consumeChannel.QueueDeclareAsync(
                _options.Value.Queue, durable: true, exclusive: false, autoDelete: false,
                cancellationToken: cancellationToken);
            await _consumeChannel.QueueDeclareAsync(
                _options.Value.DeadLetterQueue, durable: true, exclusive: false, autoDelete: false,
                cancellationToken: cancellationToken);
            await _consumeChannel.QueueBindAsync(
                _options.Value.Queue, _options.Value.Exchange, _options.Value.RoutingKey,
                cancellationToken: cancellationToken);
            await _consumeChannel.BasicQosAsync(0, prefetchCount: 50, global: false, cancellationToken: cancellationToken);
            _declared = true;
            return _publishChannel;
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            _logger.LogWarning(ex, "RabbitMQ analytics connection unavailable; redirect path is unaffected.");
            await ResetCoreAsync();
            return null;
        }
        finally
        {
            _connectGate.Release();
        }
    }

    private async Task ResetAsync()
    {
        await _connectGate.WaitAsync();
        try { await ResetCoreAsync(); }
        finally { _connectGate.Release(); }
    }

    private async Task ResetCoreAsync()
    {
        _declared = false;
        if (_consumeChannel is not null)
        {
            try { await _consumeChannel.CloseAsync(); await _consumeChannel.DisposeAsync(); } catch { /* best effort */ }
            _consumeChannel = null;
        }
        if (_publishChannel is not null)
        {
            try { await _publishChannel.CloseAsync(); await _publishChannel.DisposeAsync(); } catch { /* best effort */ }
            _publishChannel = null;
        }
        if (_connection is not null)
        {
            try { await _connection.CloseAsync(); await _connection.DisposeAsync(); } catch { /* best effort */ }
            _connection = null;
        }
    }

    public async ValueTask DisposeAsync()
    {
        await ResetAsync();
        _connectGate.Dispose();
    }
}
