using System.Net;
using System.Text;
using Stellwerk.Mcp.Api;

namespace Stellwerk.Mcp.Tests;

/// <summary>Fake-Server für die Stellwerk-API: merkt sich die Anfrage und antwortet mit dem Vorgegebenen.</summary>
public sealed class FakeHandler(Func<HttpRequestMessage, string?, HttpResponseMessage> antwort) : HttpMessageHandler
{
    public List<(HttpRequestMessage Anfrage, string? Body)> Anfragen { get; } = [];

    public (HttpRequestMessage Anfrage, string? Body) Letzte => Anfragen[^1];

    public static FakeHandler Json(HttpStatusCode status, string json) =>
        new((_, _) => new HttpResponseMessage(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") });

    protected override async Task<HttpResponseMessage> SendAsync(HttpRequestMessage request, CancellationToken ct)
    {
        var body = request.Content is null ? null : await request.Content.ReadAsStringAsync(ct);
        Anfragen.Add((request, body));
        return antwort(request, body);
    }

    /// <summary>Client mit der gleichen Basisadresse und dem gleichen Token-Kopf wie im Betrieb.</summary>
    public StellwerkApi Client(string token = "test-token-nur-fuer-tests")
    {
        var http = new HttpClient(this) { BaseAddress = new Uri("http://stellwerk.test/api/v1/") };
        http.DefaultRequestHeaders.Authorization = new("Bearer", token);
        return new StellwerkApi(http);
    }
}
