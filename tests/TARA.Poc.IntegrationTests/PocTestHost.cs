using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;

namespace TARA.Poc.IntegrationTests;

internal static class PocTestHost
{
    public static WebApplicationFactory<TARA.Poc.MockBackend.Program> CreateMockFactory() =>
        new WebApplicationFactory<TARA.Poc.MockBackend.Program>()
            .WithWebHostBuilder(builder => builder.UseEnvironment("Development"));
}