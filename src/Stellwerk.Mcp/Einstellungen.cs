namespace Stellwerk.Mcp;

/// <summary>
/// Konfiguration, ausschliesslich aus Umgebungsvariablen (siehe .env.example).
/// Fehlt ein Pflichtwert, startet der Server nicht (SR-54): Ohne funktionierende Anmeldung geht nichts online.
/// </summary>
public sealed record Einstellungen(Uri ApiUrl, string ApiToken, Anmeldung Anmeldung)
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

        return new Einstellungen(apiUrl, token.Trim(), Anmeldung.Laden(konfiguration));
    }

    /// <summary>Eigener Port, getrennt vom Dashboard (MCP_PORT).</summary>
    public static int Port(IConfiguration konfiguration) =>
        int.TryParse(konfiguration["MCP_PORT"], out var port) && port is > 0 and < 65536 ? port : StandardPort;
}

/// <summary>
/// Anmeldung per OAuth. Der Aussteller (zum Beispiel Pocket ID) ist austauschbar,
/// der Server kennt nur seine Adresse, seine eigene öffentliche Adresse und das eine erlaubte Konto.
/// </summary>
/// <param name="Aussteller">Adresse des Authorization Servers (iss), nur https.</param>
/// <param name="OeffentlicheUrl">Adresse des MCP-Endpunkts, wie Claude sie eingibt (enthält /mcp). Ist zugleich die Zielgruppe (aud).</param>
/// <param name="ErlaubtesKonto">Wert des Claims «sub» des einen erlaubten Kontos.</param>
/// <param name="Scope">Optional: Scope, den das Token tragen muss.</param>
public sealed record Anmeldung(Uri Aussteller, Uri OeffentlicheUrl, string ErlaubtesKonto, string? Scope)
{
    public static Anmeldung Laden(IConfiguration konfiguration)
    {
        var aussteller = Https(konfiguration["OAUTH_ISSUER"], "OAUTH_ISSUER");
        var oeffentlich = Https(konfiguration["MCP_PUBLIC_URL"], "MCP_PUBLIC_URL");
        var konto = konfiguration["OAUTH_ALLOWED_SUB"];
        if (string.IsNullOrWhiteSpace(konto))
        {
            throw new InvalidOperationException("OAUTH_ALLOWED_SUB fehlt: Es muss genau ein Konto erlaubt sein.");
        }

        var scope = konfiguration["OAUTH_SCOPE"];
        return new Anmeldung(aussteller, oeffentlich, konto.Trim(), string.IsNullOrWhiteSpace(scope) ? null : scope.Trim());
    }

    static Uri Https(string? wert, string name) =>
        Uri.TryCreate(wert, UriKind.Absolute, out var uri) && uri.Scheme == Uri.UriSchemeHttps
            ? uri
            : throw new InvalidOperationException($"{name} fehlt oder ist keine https-Adresse.");
}
