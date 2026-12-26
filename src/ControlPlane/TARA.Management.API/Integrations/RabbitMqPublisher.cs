using System.Text;
using RabbitMQ.Client;

namespace TARA.Management.API.Integrations;

public sealed class RabbitMqPublisher(
    IConfiguration configuration,
    ILogger<RabbitMqPublisher> logger) : IDisposable
{
    private readonly SemaphoreSlim _gate = new(1, 1);
    private IConnection? _connection;
    private IChannel? _channel;
    private bool _exchangeDeclared;

    public bool IsEnabled => configuration.GetValue("Tara:Integrations:RabbitMq:Enabled", false);

    public async Task<bool> TryPublishAsync(string eventType, string payload, CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            var channel = await GetOrCreateChannelAsync(cancellationToken);
            var exchange = configuration["Tara:Integrations:RabbitMq:Exchange"] ?? "tara.events";
            if (!_exchangeDeclared)
            {
                var exchangeType = configuration["Tara:Integrations:RabbitMq:ExchangeType"] ?? "topic";
                await channel.ExchangeDeclareAsync(
                    exchange: exchange,
                    type: exchangeType,
                    durable: true,
                    autoDelete: false,
                    cancellationToken: cancellationToken);
                _exchangeDeclared = true;
            }

            var routingKey = BuildRoutingKey(eventType);
            var body = Encoding.UTF8.GetBytes(payload);
            var props = new BasicProperties { ContentType = "application/json", DeliveryMode = DeliveryModes.Persistent };
            await channel.BasicPublishAsync(
                exchange: exchange,
                routingKey: routingKey,
                mandatory: false,
                basicProperties: props,
                body: body,
                cancellationToken: cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogWarning(ex, "RabbitMQ publish failed for {EventType}.", eventType);
            await ResetConnectionAsync();
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    public async Task<bool> TryPingAsync(CancellationToken cancellationToken)
    {
        if (!IsEnabled)
        {
            return false;
        }

        await _gate.WaitAsync(cancellationToken);
        try
        {
            _ = await GetOrCreateChannelAsync(cancellationToken);
            return true;
        }
        catch (Exception ex)
        {
            logger.LogDebug(ex, "RabbitMQ ping failed.");
            await ResetConnectionAsync();
            return false;
        }
        finally
        {
            _gate.Release();
        }
    }

    private async Task<IChannel> GetOrCreateChannelAsync(CancellationToken cancellationToken)
    {
        if (_channel is { IsOpen: true })
        {
            return _channel;
        }

        await ResetConnectionAsync();

        var factory = new ConnectionFactory
        {
            HostName = configuration["Tara:Integrations:RabbitMq:HostName"] ?? "localhost",
            Port = configuration.GetValue("Tara:Integrations:RabbitMq:Port", 5672),
            UserName = configuration["Tara:Integrations:RabbitMq:UserName"] ?? "guest",
            Password = configuration["Tara:Integrations:RabbitMq:Password"] ?? "guest",
            VirtualHost = configuration["Tara:Integrations:RabbitMq:VirtualHost"] ?? "/",
        };

        _connection = await factory.CreateConnectionAsync(cancellationToken);
        _channel = await _connection.CreateChannelAsync(cancellationToken: cancellationToken);
        _exchangeDeclared = false;
        return _channel;
    }

    private async Task ResetConnectionAsync()
    {
        if (_channel is not null)
        {
            try
            {
                await _channel.CloseAsync();
                await _channel.DisposeAsync();
            }
            catch
            {
                // ignore cleanup errors
            }

            _channel = null;
        }

        if (_connection is not null)
        {
            try
            {
                await _connection.CloseAsync();
                await _connection.DisposeAsync();
            }
            catch
            {
                // ignore cleanup errors
            }

            _connection = null;
        }

        _exchangeDeclared = false;
    }

    private string BuildRoutingKey(string eventType)
    {
        var prefix = configuration["Tara:Integrations:RabbitMq:RoutingKeyPrefix"] ?? "tara";
        var key = eventType.Trim().Replace(' ', '.');
        return $"{prefix}.{key}".ToLowerInvariant();
    }

    public void Dispose()
    {
        _gate.Wait();
        try
        {
            ResetConnectionAsync().GetAwaiter().GetResult();
        }
        finally
        {
            _gate.Release();
            _gate.Dispose();
        }
    }
}