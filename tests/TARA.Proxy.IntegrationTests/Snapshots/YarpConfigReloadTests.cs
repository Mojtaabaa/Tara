using System.Text.Json;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.Hosting;
using Microsoft.Extensions.Hosting.Internal;
using Microsoft.Extensions.Logging.Abstractions;
using TARA.Common.IO;
using TARA.Common.Snapshots;
using TARA.Runtime.Configuration;

namespace TARA.Tests.ProxyIntegration.Snapshots;

public sealed class YarpConfigReloadTests : IDisposable
{
    private readonly string _lkgDir = Path.Combine(Path.GetTempPath(), $"tara-proxy-reload-{Guid.NewGuid():N}");

    public YarpConfigReloadTests() => Directory.CreateDirectory(_lkgDir);

    public void Dispose()
    {
        try { Directory.Delete(_lkgDir, recursive: true); } catch { /* best-effort */ }
    }

    [Fact]
    public async Task Reload_signals_yarp_change_token_and_exposes_new_routes()
    {
        var provider = new TaraProxyConfigProvider(
            new ConfigurationBuilder().Build(),
            new LkgSnapshotLoader(NullLogger<LkgSnapshotLoader>.Instance),
            new HostingEnvironment { EnvironmentName = Environments.Production },
            NullLogger<TaraProxyConfigProvider>.Instance,
            lkgDirectory: _lkgDir);
        using (provider)
        {
            var initialConfig = provider.GetConfig();
            Assert.Empty(initialConfig.Routes);
            Assert.False(provider.HasValidLkg);

            var changed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
            using var registration = initialConfig.ChangeToken.RegisterChangeCallback(_ => changed.TrySetResult(), null);

            var reverseProxy = JsonSerializer.SerializeToElement(new
            {
                Routes = new Dictionary<string, object>
                {
                    ["route-Test"] = new
                    {
                        ClusterId = "Test",
                        Match = new { Path = "/{**catch-all}" },
                        Order = 10000,
                    },
                },
                Clusters = new Dictionary<string, object>
                {
                    ["Test"] = new
                    {
                        Destinations = new Dictionary<string, object>
                        {
                            ["d1"] = new { Address = "http://127.0.0.1:1/" },
                        },
                    },
                },
            });
            var canonical = SnapshotIntegrity.CanonicalUtf8(reverseProxy);
            var sha256 = SnapshotIntegrity.ComputeSha256Hex(canonical);
            var snapshotFile = LkgPaths.SnapshotFileNameFor(1);
            var snapshotJson = JsonSerializer.Serialize(
                new { ReverseProxy = reverseProxy },
                new JsonSerializerOptions { WriteIndented = true });
            await AtomicFile.WriteAllTextAsync(Path.Combine(_lkgDir, snapshotFile), snapshotJson);
            var manifestJson = JsonSerializer.Serialize(new
            {
                Version = 1,
                Sha256 = sha256,
                File = snapshotFile,
            });
            await AtomicFile.WriteAllTextAsync(
                Path.Combine(_lkgDir, LkgPaths.ActiveManifestFileName),
                manifestJson);

            await changed.Task.WaitAsync(TimeSpan.FromSeconds(5));

            var deadline = DateTime.UtcNow.AddSeconds(5);
            while (DateTime.UtcNow < deadline && provider.GetConfig().Routes.Count == 0)
                await Task.Delay(25);

            var current = provider.GetConfig();
            Assert.True(provider.HasValidLkg);
            Assert.Equal(1, provider.ActiveVersion);
            Assert.Single(current.Routes);
            Assert.Equal("route-Test", current.Routes[0].RouteId);
            Assert.NotSame(initialConfig, current);
            Assert.True(initialConfig.ChangeToken.HasChanged);
            Assert.False(current.ChangeToken.HasChanged);
        }
    }
}
