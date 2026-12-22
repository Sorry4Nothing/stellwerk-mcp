using ModelContextProtocol.Client;
using ModelContextProtocol.Protocol;
using Stellwerk.Mcp.Api;

namespace Stellwerk.Mcp.Tests;

/// <summary>Echter MCP-Client gegen den Server im Speicher, die API dahinter ist ein FakeHandler.</summary>
public sealed class McpTestClient : IAsyncDisposable
{
    readonly TestServer _server;

    McpTestClient(TestServer server, McpClient client, FakeHandler api)
    {
        _server = server;
        Client = client;
        Api = api;
    }

    public McpClient Client { get; }

    public FakeHandler Api { get; }

    public static async Task<McpTestClient> Starten(FakeHandler api, string? token = null)
    {
        var server = new TestServer(
            dienste: d => d.AddHttpClient<IStellwerkApi, StellwerkApi>().ConfigurePrimaryHttpMessageHandler(() => api));
        var http = server.CreateClient();
        http.Anmelden(token);
        var transport = new HttpClientTransport(
            new() { Endpoint = new("http://localhost/mcp"), TransportMode = HttpTransportMode.StreamableHttp },
            http);
        return new McpTestClient(server, await McpClient.CreateAsync(transport), api);
    }

    /// <summary>Ruft ein Werkzeug auf und gibt den Text und das Fehlerkennzeichen zurück.</summary>
    public async Task<(string Text, bool Fehler)> Aufruf(string name, Dictionary<string, object?>? args = null)
    {
        var ergebnis = await Client.CallToolAsync(name, args);
        var text = string.Concat(ergebnis.Content.OfType<TextContentBlock>().Select(t => t.Text));
        return (text, ergebnis.IsError ?? false);
    }

    public async ValueTask DisposeAsync()
    {
        await Client.DisposeAsync();
        _server.Dispose();
    }
}
