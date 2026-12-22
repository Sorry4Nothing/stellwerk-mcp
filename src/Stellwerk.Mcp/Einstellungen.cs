namespace Stellwerk.Mcp;

/// <summary>
/// Konfiguration, ausschliesslich aus Umgebungsvariablen (siehe .env.example).
/// Fehlt ein Pflichtwert, startet der Server nicht (SR-54).
/// </summary>
public sealed record Einstellungen(Uri ApiUrl, string ApiToken)
{
    public const int StandardPort = 8081;

    public static Einstellungen Laden(IConfiguration konfiguration)
    {
        var url = konfiguration["STELLWERK_API_URL"];
        if (!Uri.TryCreate(url, UriKind.Absolute, out var apiUrl)
            || (apiUrl.Scheme != Uri.UriSchemeHttp && apiUrl.Scheme != Uri.UriSchemeHttps))
        {
            throw new InvalidOperationException("STELLWERK_API_URL fehlt oder ist keine http(s)-Adresse.");
        }

        var token = konfiguration["STELLWERK_API_TOKEN"];
        if (string.IsNullOrWhiteSpace(token))
        {
            throw new InvalidOperationException("STELLWERK_API_TOKEN fehlt.");
        }

        return new Einstellungen(apiUrl, token.Trim());
    }

    /// <summary>Eigener Port, getrennt vom Dashboard (MCP_PORT).</summary>
    public static int Port(IConfiguration konfiguration) =>
        int.TryParse(konfiguration["MCP_PORT"], out var port) && port is > 0 and < 65536 ? port : StandardPort;
}
