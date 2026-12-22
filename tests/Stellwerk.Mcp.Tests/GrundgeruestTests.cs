using System.Net;
using System.Text;
using Microsoft.Extensions.Configuration;

namespace Stellwerk.Mcp.Tests;

public class GrundgeruestTests
{
    [Fact]
    public async Task Health_antwortet_ohne_Anmeldung()
    {
        using var server = new TestServer();
        var antwort = await server.CreateClient().GetAsync("/health");

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        Assert.Contains("ok", await antwort.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task Mcp_spricht_Streamable_HTTP()
    {
        using var server = new TestServer();
        var client = server.CreateClient();
        client.Anmelden();
        var anfrage = new HttpRequestMessage(HttpMethod.Post, "/mcp")
        {
            Content = new StringContent(
                """{"jsonrpc":"2.0","id":1,"method":"initialize","params":{"protocolVersion":"2025-06-18","capabilities":{},"clientInfo":{"name":"test","version":"1"}}}""",
                Encoding.UTF8,
                "application/json"),
        };
        anfrage.Headers.Accept.ParseAdd("application/json");
        anfrage.Headers.Accept.ParseAdd("text/event-stream");

        var antwort = await client.SendAsync(anfrage);
        var text = await antwort.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, antwort.StatusCode);
        Assert.Contains("serverInfo", text);
    }

    static IConfiguration Konfig(params (string, string?)[] werte) =>
        new ConfigurationBuilder().AddInMemoryCollection(werte.ToDictionary(w => w.Item1, w => w.Item2)).Build();

    [Fact]
    public void Einstellungen_verlangen_Url_und_Token()
    {
        Assert.Throws<InvalidOperationException>(() => Einstellungen.Laden(Konfig()));
        Assert.Throws<InvalidOperationException>(() =>
            Einstellungen.Laden(Konfig(("STELLWERK_API_URL", "ftp://x"), ("STELLWERK_API_TOKEN", "t"))));
        Assert.Throws<InvalidOperationException>(() =>
            Einstellungen.Laden(Konfig(("STELLWERK_API_URL", "http://x"), ("STELLWERK_API_TOKEN", " "))));

        var ok = Einstellungen.Laden(new ConfigurationBuilder().AddInMemoryCollection(TestServer.Standard).Build());
        Assert.Equal("test-token-nur-fuer-tests", ok.ApiToken);
    }

    [Theory]
    [InlineData("OAUTH_ISSUER")]
    [InlineData("MCP_PUBLIC_URL")]
    [InlineData("OAUTH_ALLOWED_SUB")]
    public void Ohne_Anmeldung_startet_nichts(string fehlt)
    {
        var werte = new Dictionary<string, string?>(TestServer.Standard);
        werte.Remove(fehlt);
        var konfig = new ConfigurationBuilder().AddInMemoryCollection(werte).Build();

        Assert.Throws<InvalidOperationException>(() => Einstellungen.Laden(konfig));
    }

    [Theory]
    [InlineData("OAUTH_ISSUER", "http://id.example.test")]
    [InlineData("MCP_PUBLIC_URL", "http://mcp.example.test/mcp")]
    [InlineData("OAUTH_ALLOWED_SUB", " ")]
    public void Anmeldung_verlangt_https_und_ein_Konto(string name, string wert)
    {
        var werte = new Dictionary<string, string?>(TestServer.Standard) { [name] = wert };
        var konfig = new ConfigurationBuilder().AddInMemoryCollection(werte).Build();

        Assert.Throws<InvalidOperationException>(() => Einstellungen.Laden(konfig));
    }

    [Fact]
    public void Port_hat_Standard_und_ist_einstellbar()
    {
        static IConfiguration Port(string? port) =>
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["MCP_PORT"] = port }).Build();

        Assert.Equal(Einstellungen.StandardPort, Einstellungen.Port(Port(null)));
        Assert.Equal(Einstellungen.StandardPort, Einstellungen.Port(Port("abc")));
        Assert.Equal(9000, Einstellungen.Port(Port("9000")));
    }

    [Fact]
    public void Start_ohne_Pflichtwerte_bricht_ab()
    {
        using var server = new TestServer([]);
        Assert.ThrowsAny<Exception>(() => server.CreateClient());
    }

    [Fact]
    public void Start_ohne_Anmeldung_bricht_ab()
    {
        var ohne = TestServer.Standard.Where(w => !w.Key.StartsWith("OAUTH_")).ToDictionary();
        using var server = new TestServer(ohne);
        Assert.ThrowsAny<Exception>(() => server.CreateClient());
    }
}
