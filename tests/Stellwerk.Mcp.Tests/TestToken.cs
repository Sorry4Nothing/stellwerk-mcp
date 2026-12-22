using System.Net.Http.Headers;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;

namespace Stellwerk.Mcp.Tests;

/// <summary>Erzeugt Tokens wie ein Aussteller, mit einzeln veränderbaren Fehlern.</summary>
public static class TestToken
{
    public static string Erstellen(
        string sub = TestServer.Konto,
        string aud = TestServer.OeffentlicheUrl,
        string iss = TestServer.Aussteller,
        TimeSpan? gueltig = null,
        SecurityKey? schluessel = null,
        string algorithmus = SecurityAlgorithms.RsaSha256,
        string? scope = null)
    {
        var jetzt = DateTime.UtcNow;
        var ablauf = jetzt + (gueltig ?? TimeSpan.FromMinutes(10));
        var beschreibung = new SecurityTokenDescriptor
        {
            Issuer = iss,
            Audience = aud,
            // Abgelaufene Tokens: Beginn und Ablauf liegen beide in der Vergangenheit.
            NotBefore = ablauf < jetzt ? ablauf.AddMinutes(-10) : jetzt.AddMinutes(-1),
            IssuedAt = ablauf < jetzt ? ablauf.AddMinutes(-10) : jetzt.AddMinutes(-1),
            Expires = ablauf,
            Claims = new Dictionary<string, object> { ["sub"] = sub },
            SigningCredentials = new SigningCredentials(schluessel ?? TestServer.Schluessel, algorithmus),
        };
        if (scope is not null)
        {
            beschreibung.Claims["scope"] = scope;
        }

        return new JsonWebTokenHandler().CreateToken(beschreibung);
    }

    public static void Anmelden(this HttpClient client, string? token = null) =>
        client.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", token ?? Erstellen());
}
