using System.Net;
using System.Text.Json;
using Microsoft.IdentityModel.Tokens;

namespace Stellwerk.Mcp.Tests;

public class AnmeldungTests
{
    static async Task<HttpResponseMessage> Aufrufen(string? token, Dictionary<string, string?>? einstellungen = null)
    {
        using var server = new TestServer(einstellungen);
        var client = server.CreateClient();
        if (token is not null)
        {
            client.Anmelden(token);
        }

        var anfrage = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent("""{"jsonrpc":"2.0","id":1,"method":"tools/list"}""", System.Text.Encoding.UTF8, "application/json"),
        };
        anfrage.Headers.Accept.ParseAdd("application/json");
        anfrage.Headers.Accept.ParseAdd("text/event-stream");
        return await client.SendAsync(anfrage);
    }

    [Fact]
    public async Task Ohne_Token_kommt_401_mit_Hinweis_auf_die_Metadaten()
    {
        var antwort = await Aufrufen(null);

        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        var kopf = antwort.Headers.WwwAuthenticate.ToString();
        Assert.StartsWith("Bearer", kopf);
        Assert.Contains("""resource_metadata="https://mcp.example.test/.well-known/oauth-protected-resource""", kopf);
    }

    [Fact]
    public async Task Metadaten_der_geschuetzten_Ressource_stehen_ohne_Anmeldung_bereit()
    {
        using var server = new TestServer();
        var antwort = await server.CreateClient().GetAsync("https://mcp.example.test/.well-known/oauth-protected-resource");

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        using var json = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync());
        Assert.Equal(TestServer.OeffentlicheUrl, json.RootElement.GetProperty("resource").GetString());
        Assert.Equal(TestServer.Aussteller, json.RootElement.GetProperty("authorization_servers")[0].GetString());
    }

    [Fact]
    public async Task Gueltiges_Token_des_erlaubten_Kontos_kommt_durch()
    {
        var antwort = await Aufrufen(TestToken.Erstellen());
        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
    }

    public static TheoryData<string, string> Ungueltige => new()
    {
        { "falsche Zielgruppe", TestToken.Erstellen(aud: "https://anderer-dienst.example.test/mcp") },
        { "falscher Aussteller", TestToken.Erstellen(iss: "https://boese.example.test") },
        { "abgelaufen", TestToken.Erstellen(gueltig: TimeSpan.FromMinutes(-5)) },
        { "fremde Signatur", TestToken.Erstellen(schluessel: TestServer.NeuerSchluessel("fremd")) },
        { "gleiche Schlüssel-Id, anderer Schlüssel", TestToken.Erstellen(schluessel: TestServer.NeuerSchluessel("test-schluessel")) },
        { "kein Token", "" },
        { "kein JWT", "irgendein-text" },
        { "alg none", UnsigniertesToken() },
        { "HMAC statt RSA", TestToken.Erstellen(schluessel: new SymmetricSecurityKey(new byte[64]), algorithmus: SecurityAlgorithms.HmacSha256) },
    };

    [Theory]
    [MemberData(nameof(Ungueltige))]
    public async Task Ungueltige_Tokens_geben_401(string fall, string token)
    {
        var antwort = await Aufrufen(token);

        Assert.True(antwort.StatusCode == HttpStatusCode.Unauthorized, $"{fall}: {antwort.StatusCode}");
        Assert.Contains("resource_metadata", antwort.Headers.WwwAuthenticate.ToString());
    }

    [Fact]
    public async Task Anderes_Konto_wird_verweigert_auch_mit_gueltigem_Token()
    {
        var antwort = await Aufrufen(TestToken.Erstellen(sub: "anderes-konto"));
        Assert.Equal(HttpStatusCode.Forbidden, antwort.StatusCode);
    }

    [Fact]
    public async Task Scope_wird_verlangt_wenn_eingestellt()
    {
        var einstellungen = new Dictionary<string, string?>(TestServer.Standard) { ["OAUTH_SCOPE"] = "stellwerk:mcp" };

        Assert.Equal(HttpStatusCode.Forbidden, (await Aufrufen(TestToken.Erstellen(), einstellungen)).StatusCode);
        Assert.Equal(HttpStatusCode.Forbidden, (await Aufrufen(TestToken.Erstellen(scope: "openid profil"), einstellungen)).StatusCode);
        Assert.Equal(HttpStatusCode.OK, (await Aufrufen(TestToken.Erstellen(scope: "openid stellwerk:mcp"), einstellungen)).StatusCode);
    }

    [Fact]
    public async Task Scope_steht_in_den_Metadaten_wenn_eingestellt()
    {
        using var server = new TestServer(new Dictionary<string, string?>(TestServer.Standard) { ["OAUTH_SCOPE"] = "stellwerk:mcp" });
        var text = await server.CreateClient().GetStringAsync("https://mcp.example.test/.well-known/oauth-protected-resource");

        Assert.Contains("stellwerk:mcp", text);
    }

    [Fact]
    public async Task Aeussere_Weiterleitungs_Kopfzeilen_aendern_die_Adresse_der_Metadaten_nicht()
    {
        using var server = new TestServer();
        var client = server.CreateClient();
        client.DefaultRequestHeaders.Add("X-Forwarded-Host", "boese.example.test");
        client.DefaultRequestHeaders.Add("X-Forwarded-Proto", "http");

        var antwort = await client.PostAsync("/mcp", new StringContent("{}", System.Text.Encoding.UTF8, "application/json"));

        Assert.Equal(HttpStatusCode.Unauthorized, antwort.StatusCode);
        Assert.DoesNotContain("boese", antwort.Headers.WwwAuthenticate.ToString());
    }

    // Token mit «alg: none», ohne Signatur: darf nie durchkommen.
    static string UnsigniertesToken()
    {
        static string B64(string s) => Base64UrlEncoder.Encode(s);
        var exp = DateTimeOffset.UtcNow.AddMinutes(10).ToUnixTimeSeconds();
        return $"{B64("""{"alg":"none","typ":"JWT"}""")}.{B64($$"""{"iss":"{{TestServer.Aussteller}}","aud":"{{TestServer.OeffentlicheUrl}}","sub":"{{TestServer.Konto}}","exp":{{exp}}}""")}.";
    }
}

public class MetadatenTests
{
    [Theory]
    [InlineData("https://mcp.example.test/.well-known/oauth-protected-resource")]
    [InlineData("https://mcp.example.test/.well-known/oauth-protected-resource/mcp")]
    [InlineData("http://localhost/.well-known/oauth-protected-resource")]
    [InlineData("https://umgeschrieben.example.test/.well-known/oauth-protected-resource/mcp")]
    public async Task Metadaten_stehen_unter_jedem_Host_und_mit_Pfad_bereit(string url)
    {
        using var server = new TestServer();
        var antwort = await server.CreateClient().GetAsync(url);

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        using var json = JsonDocument.Parse(await antwort.Content.ReadAsStringAsync());
        Assert.Equal(TestServer.OeffentlicheUrl, json.RootElement.GetProperty("resource").GetString());
        Assert.Equal(TestServer.Aussteller, json.RootElement.GetProperty("authorization_servers")[0].GetString());
    }
}
