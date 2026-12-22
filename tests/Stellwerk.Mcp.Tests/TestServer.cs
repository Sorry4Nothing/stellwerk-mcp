using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.AspNetCore.Hosting;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;

namespace Stellwerk.Mcp.Tests;

/// <summary>Startet den Server im Speicher mit erfundener Konfiguration.</summary>
public sealed class TestServer(Dictionary<string, string?>? einstellungen = null, Action<IServiceCollection>? dienste = null)
    : WebApplicationFactory<Program>
{
    public static readonly Dictionary<string, string?> Standard = new()
    {
        ["STELLWERK_API_URL"] = "http://stellwerk.test/api/v1/",
        ["STELLWERK_API_TOKEN"] = "test-token-nur-fuer-tests",
    };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, konfig) =>
            konfig.AddInMemoryCollection(einstellungen ?? Standard));
        if (dienste is not null)
        {
            builder.ConfigureTestServices(dienste);
        }
    }
}
