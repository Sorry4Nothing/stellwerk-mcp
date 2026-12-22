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

    [Fact]
    public void Einstellungen_verlangen_Url_und_Token()
    {
        static IConfiguration Konfig(params (string, string?)[] werte) =>
            new ConfigurationBuilder().AddInMemoryCollection(werte.ToDictionary(w => w.Item1, w => w.Item2)).Build();

        Assert.Throws<InvalidOperationException>(() => Einstellungen.Laden(Konfig()));
        Assert.Throws<InvalidOperationException>(() =>
            Einstellungen.Laden(Konfig(("STELLWERK_API_URL", "ftp://x"), ("STELLWERK_API_TOKEN", "t"))));
        Assert.Throws<InvalidOperationException>(() =>
            Einstellungen.Laden(Konfig(("STELLWERK_API_URL", "http://x"), ("STELLWERK_API_TOKEN", " "))));

        var ok = Einstellungen.Laden(Konfig(("STELLWERK_API_URL", "http://x"), ("STELLWERK_API_TOKEN", "t")));
        Assert.Equal("t", ok.ApiToken);
    }

    [Fact]
    public void Port_hat_Standard_und_ist_einstellbar()
    {
        static IConfiguration Konfig(string? port) =>
            new ConfigurationBuilder().AddInMemoryCollection(new Dictionary<string, string?> { ["MCP_PORT"] = port }).Build();

        Assert.Equal(Einstellungen.StandardPort, Einstellungen.Port(Konfig(null)));
        Assert.Equal(Einstellungen.StandardPort, Einstellungen.Port(Konfig("abc")));
        Assert.Equal(9000, Einstellungen.Port(Konfig("9000")));
    }

    [Fact]
    public void Start_ohne_Pflichtwerte_bricht_ab()
    {
        using var server = new TestServer([]);
        Assert.ThrowsAny<Exception>(() => server.CreateClient());
    }
}
