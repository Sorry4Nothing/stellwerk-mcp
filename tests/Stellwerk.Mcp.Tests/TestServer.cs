using System.Security.Cryptography;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.AspNetCore.TestHost;
using Microsoft.Extensions.Configuration;
using Microsoft.IdentityModel.Protocols.OpenIdConnect;
using Microsoft.IdentityModel.Tokens;

namespace Stellwerk.Mcp.Tests;

/// <summary>Startet den Server im Speicher mit erfundener Konfiguration und einem Test-Aussteller ohne Netz.</summary>
public sealed class TestServer(Dictionary<string, string?>? einstellungen = null, Action<IServiceCollection>? dienste = null)
    : WebApplicationFactory<Program>
{
    public const string Aussteller = "https://id.example.test";
    public const string OeffentlicheUrl = "https://mcp.example.test/mcp";
    public const string Konto = "konto-1";

    public static readonly Dictionary<string, string?> Standard = new()
    {
        ["STELLWERK_API_URL"] = "http://stellwerk.test/api/v1/",
        ["STELLWERK_API_TOKEN"] = "test-token-nur-fuer-tests",
        ["OAUTH_ISSUER"] = Aussteller,
        ["MCP_PUBLIC_URL"] = OeffentlicheUrl,
        ["OAUTH_ALLOWED_SUB"] = Konto,
    };

    /// <summary>Schlüssel des Test-Ausstellers. Tokens mit einem anderen Schlüssel müssen scheitern.</summary>
    public static readonly RsaSecurityKey Schluessel = NeuerSchluessel("test-schluessel");

    public static RsaSecurityKey NeuerSchluessel(string kid) => new(RSA.Create(2048)) { KeyId = kid };

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.ConfigureAppConfiguration((_, konfig) =>
            konfig.AddInMemoryCollection(einstellungen ?? Standard));
        builder.ConfigureTestServices(d =>
        {
            // Statt der Entdeckung per Netz: fester Aussteller mit dem Test-Schlüssel.
            d.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme).Configure(o =>
            {
                o.Authority = null;
                o.MetadataAddress = null!;
                var konfiguration = new OpenIdConnectConfiguration { Issuer = Aussteller };
                konfiguration.SigningKeys.Add(Schluessel);
                o.Configuration = konfiguration;
            });
            dienste?.Invoke(d);
        });
    }
}
