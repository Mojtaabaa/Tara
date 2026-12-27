using System.Net.Http.Json;
using System.Threading.Channels;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using TARA.Contracts.Links;

namespace TARA.LinkResolver;

public interface ILinkEventSink
{
    bool TryEnqueue(LinkClickEventDto linkEvent);
    int DroppedCount { get; }
    int QueueDepth { get; }
}

public sealed class LinkEventSink : ILinkEventSink
{
    private readonly Channel<LinkClickEventDto> _channel;
    private readonly LinkMetrics _metrics;
    private long _dropped;

    public LinkEventSink(IOptions<LinkResolverOptions> options, LinkMetrics metrics)
    {
        _metrics = metrics;
        var capacity = Math.Clamp(options.Value.Analytics.QueueCapacity, 1, 1_000_000);
        _channel = Channel.CreateBounded<LinkClickEventDto>(new BoundedChannelOptions(capacity)
        {
            FullMode = BoundedChannelFullMode.Wait,
            SingleReader = true,
            SingleWriter = false,
        });
    }

    public ChannelReader<LinkClickEventDto> Reader => _channel.Reader;
    public int DroppedCount => (int)Interlocked.Read(ref _dropped);
    public int QueueDepth => _channel.Reader.Count;

    public bool TryEnqueue(LinkClickEventDto linkEvent)
    {
        if (_channel.Writer.TryWrite(linkEvent))
        {
            _metrics.AnalyticsQueueDepth.Add(1);
            return true;
        }

        Interlocked.Increment(ref _dropped);
        _metrics.AnalyticsEventsDroppedTotal.Add(1);
        return false;
    }

    public void MarkDequeued() => _metrics.AnalyticsQueueDepth.Add(-1);
    public void MarkDropped(int count)
    {
        Interlocked.Add(ref _dropped, count);
        _metrics.AnalyticsEventsDroppedTotal.Add(count);
        _metrics.AnalyticsQueueDepth.Add(-count);
    }
}

public sealed class LinkEventDispatchService(
    LinkEventSink sink,
    IOptions<LinkResolverOptions> options,
    IHttpClientFactory httpClientFactory,
    ILogger<LinkEventDispatchService> logger) : BackgroundService
{
    private static readonly System.Text.Json.JsonSerializerOptions JsonOptions = new(System.Text.Json.JsonSerializerDefaults.Web);
    private bool _warnedUnconfigured;

    protected override async Task ExecuteAsync(CancellationToken stoppingToken)
    {
        var settings = options.Value.Analytics;
        if (!settings.Enabled)
            return;

        var batchSize = Math.Clamp(settings.BatchSize, 1, 1000);
        var interval = TimeSpan.FromMilliseconds(Math.Clamp(settings.FlushIntervalMs, 100, 60_000));

        while (!stoppingToken.IsCancellationRequested)
        {
            var batch = new List<LinkClickEventDto>(batchSize);
            try
            {
                if (await sink.Reader.WaitToReadAsync(stoppingToken))
                {
                    while (batch.Count < batchSize && sink.Reader.TryRead(out var item))
                    {
                        batch.Add(item);
                        sink.MarkDequeued();
                    }
                }
            }
            catch (OperationCanceledException)
            {
                break;
            }

            if (batch.Count == 0)
            {
                try { await Task.Delay(interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
                continue;
            }

            await SendBatchAsync(batch, stoppingToken);
            // The flush interval is an idle delay, not a throughput throttle. When a backlog exists,
            // continue draining immediately so sustained traffic does not overflow the bounded queue.
            if (sink.Reader.Count == 0)
            {
                try { await Task.Delay(interval, stoppingToken); }
                catch (OperationCanceledException) { break; }
            }
        }
    }

    private async Task SendBatchAsync(IReadOnlyList<LinkClickEventDto> batch, CancellationToken cancellationToken)
    {
        var settings = options.Value.Analytics;
        var url = settings.IngestionUrl;
        if (string.IsNullOrWhiteSpace(url))
        {
            if (!_warnedUnconfigured)
            {
                logger.LogWarning("Link analytics ingestion URL is not configured; events are dropped (count={Count}).", batch.Count);
                _warnedUnconfigured = true;
            }

            sink.MarkDropped(batch.Count);
            return;
        }

        var attempts = Math.Clamp(settings.MaxRetries, 1, 5);
        for (var attempt = 1; attempt <= attempts; attempt++)
        {
            try
            {
                var client = httpClientFactory.CreateClient("TaraLinkAnalytics");
                using var request = new HttpRequestMessage(HttpMethod.Post, url)
                {
                    Content = JsonContent.Create(new LinkAnalyticsIngestRequest(settings.NodeId, batch), options: JsonOptions),
                };
                if (!string.IsNullOrWhiteSpace(settings.IngestApiKey))
                    request.Headers.TryAddWithoutValidation("X-Tara-Link-Ingest-Key", settings.IngestApiKey);
                request.Headers.TryAddWithoutValidation("Idempotency-Key", Guid.NewGuid().ToString("N"));

                using var response = await client.SendAsync(request, cancellationToken);
                if (response.IsSuccessStatusCode)
                    return;
                if (attempt == attempts)
                {
                    logger.LogWarning("Link analytics ingestion returned HTTP {StatusCode}; dropping {Count} events.",
                        (int)response.StatusCode, batch.Count);
                    sink.MarkDropped(batch.Count);
                    return;
                }
            }
            catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
            {
                sink.MarkDropped(batch.Count);
                return;
            }
            catch (Exception ex)
            {
                if (attempt == attempts)
                {
                    logger.LogWarning(ex, "Link analytics ingestion failed; dropping {Count} events.", batch.Count);
                    sink.MarkDropped(batch.Count);
                    return;
                }
            }

            try
            {
                await Task.Delay(Math.Max(10, settings.RetryDelayMs) * attempt, cancellationToken);
            }
            catch (OperationCanceledException)
            {
                sink.MarkDropped(batch.Count);
                return;
            }
        }
    }
}
