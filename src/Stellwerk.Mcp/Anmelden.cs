using System.Security.Claims;
using Microsoft.AspNetCore.Authentication.JwtBearer;
using Microsoft.IdentityModel.Tokens;
using ModelContextProtocol.AspNetCore.Authentication;

namespace Stellwerk.Mcp;

/// <summary>
/// OAuth-Schutz für /mcp: Das Token ist ein JWT des Ausstellers (Signatur, Aussteller, Zielgruppe, Ablauf
/// werden immer geprüft, SR-07). Zugelassen ist nur das eine konfigurierte Konto. Alles andere gibt 401.
/// </summary>
public static class Anmelden
{
    public const string Richtlinie = "Konto";

    // Allowlist, nie «none» und nie HMAC (SR-07).
    static readonly string[] Algorithmen = ["RS256", "RS384", "RS512", "PS256", "PS384", "PS512", "ES256", "ES384", "ES512"];

    public static IServiceCollection AddAnmeldung(this IServiceCollection dienste)
    {
        dienste.AddAuthentication(o =>
            {
                o.DefaultAuthenticateScheme = JwtBearerDefaults.AuthenticationScheme;
                // Die Antwort 401 trägt den Hinweis auf die Metadaten der geschützten Ressource.
                o.DefaultChallengeScheme = McpAuthenticationDefaults.AuthenticationScheme;
            })
            .AddJwtBearer()
            .AddMcp();

        // Die Werte kommen erst beim ersten Gebrauch aus den Einstellungen.
        dienste.AddOptions<JwtBearerOptions>(JwtBearerDefaults.AuthenticationScheme)
            .Configure<Einstellungen, ILoggerFactory>((o, e, logs) =>
            {
                var log = logs.CreateLogger("Anmeldung");
                var a = e.Anmeldung;
                o.Authority = a.Aussteller.AbsoluteUri.TrimEnd('/');
                o.RequireHttpsMetadata = true;
                o.MapInboundClaims = false;
                o.TokenValidationParameters = new TokenValidationParameters
                {
                    ValidateIssuer = true,
                    ValidIssuer = a.Aussteller.AbsoluteUri.TrimEnd('/'),
                    ValidateAudience = true,
                    ValidAudience = a.OeffentlicheUrl.AbsoluteUri,
                    ValidateLifetime = true,
                    ValidateIssuerSigningKey = true,
                    RequireSignedTokens = true,
                    RequireExpirationTime = true,
                    ValidAlgorithms = Algorithmen,
                    ClockSkew = TimeSpan.FromSeconds(30),
                };

                // SR-52: Abgewiesene Anmeldungen ins Log, nie das Token selbst.
                o.Events = new JwtBearerEvents
                {
                    OnAuthenticationFailed = ctx =>
                    {
                        log.LogWarning("Token abgewiesen: {Grund}", ctx.Exception.GetType().Name);
                        return Task.CompletedTask;
                    },
                    OnForbidden = ctx =>
                    {
                        log.LogWarning("Zugriff verweigert: Konto nicht erlaubt");
                        return Task.CompletedTask;
                    },
                };
            });

        dienste.AddOptions<McpAuthenticationOptions>(McpAuthenticationDefaults.AuthenticationScheme)
            .Configure<Einstellungen>((o, e) =>
            {
                var a = e.Anmeldung;
                // Feste öffentliche Adresse, damit hinter einem Tunnel nichts von Weiterleitungs-Kopfzeilen abhängt.
                o.ResourceMetadataUri = new Uri(new Uri(a.OeffentlicheUrl.GetLeftPart(UriPartial.Authority)), "/.well-known/oauth-protected-resource");
                o.ResourceMetadata = new()
                {
                    Resource = a.OeffentlicheUrl.AbsoluteUri,
                    AuthorizationServers = { a.Aussteller.AbsoluteUri.TrimEnd('/') },
                };
                if (a.Scope is not null)
                {
                    o.ResourceMetadata.ScopesSupported = [a.Scope];
                }
            });

        dienste.AddOptions<Microsoft.AspNetCore.Authorization.AuthorizationOptions>()
            .Configure<Einstellungen>((o, e) =>
            {
                var a = e.Anmeldung;
                o.AddPolicy(Richtlinie, p =>
                {
                    p.RequireAuthenticatedUser();
                    p.RequireAssertion(ctx => ctx.User.FindAll("sub").Any(c => c.Value == a.ErlaubtesKonto)
                        && (a.Scope is null || HatScope(ctx.User, a.Scope)));
                });
            });

        return dienste.AddAuthorization();
    }

    // «scope» (Text mit Leerzeichen) oder «scp» (Liste oder Text).
    static bool HatScope(ClaimsPrincipal nutzer, string scope) =>
        nutzer.FindAll("scope").Concat(nutzer.FindAll("scp"))
            .SelectMany(c => c.Value.Split(' ', StringSplitOptions.RemoveEmptyEntries))
            .Contains(scope);
}

public static class AnmeldenEndpunkte
{
    /// <summary>
    /// Metadaten der geschützten Ressource (RFC 9728) unabhängig von der Host-Kopfzeile, auch mit Pfad
    /// (<c>/.well-known/oauth-protected-resource/mcp</c>). Das SDK liefert sie nur bei passendem Host.
    /// Ein Tunnel oder Proxy, der den Host umschreibt, würde sonst die Anmeldung verhindern.
    /// </summary>
    public static void MapMetadaten(this WebApplication app)
    {
        app.MapGet("/.well-known/oauth-protected-resource/{**pfad}", Metadaten);
        app.MapGet("/.well-known/oauth-protected-resource", Metadaten);
    }

    static IResult Metadaten(Einstellungen e) => Results.Json(new Dictionary<string, object>
    {
        ["resource"] = e.Anmeldung.OeffentlicheUrl.AbsoluteUri,
        ["authorization_servers"] = new[] { e.Anmeldung.Aussteller.AbsoluteUri.TrimEnd('/') },
        ["bearer_methods_supported"] = new[] { "header" },
        ["scopes_supported"] = e.Anmeldung.Scope is null ? Array.Empty<string>() : [e.Anmeldung.Scope],
    });
}
