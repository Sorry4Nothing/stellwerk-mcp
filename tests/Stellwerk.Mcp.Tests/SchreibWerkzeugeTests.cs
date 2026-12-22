using System.Net;
using System.Text;

namespace Stellwerk.Mcp.Tests;

public class SchreibWerkzeugeTests
{
    const string Stelle = """{"id":7,"titel":"Beispiel","firma":"Muster AG","status":"gefunden","match":85,"notizen":"alt","erstmals_gesehen":"2026-01-02T03:04:05Z","zuletzt_gesehen":"2026-01-02T03:04:05Z"}""";
    const string Dossier = """{"id":3,"job_id":7,"version":2,"json":"{}","erstellt":"2026-01-02T03:04:05Z"}""";

    static HttpResponseMessage Antwort(HttpStatusCode status, string json) =>
        new(status) { Content = new StringContent(json, Encoding.UTF8, "application/json") };

    static FakeHandler Api(HttpStatusCode status, string json) => FakeHandler.Json(status, json);

    [Fact]
    public async Task Es_gibt_kein_Loeschen_und_keinen_Versand()
    {
        await using var t = await McpTestClient.Starten(Api(HttpStatusCode.OK, "{}"));
        var namen = (await t.Client.ListToolsAsync()).Select(w => w.Name).Order(StringComparer.Ordinal).ToArray();

        Assert.Equal(
            new[] { "dossier_erzeugen", "dossier_text_ablegen", "match_setzen", "notiz_hinzufuegen", "profil_lesen",
             "stammdaten_lesen", "stelle_hinzufuegen", "stelle_lesen", "status_setzen", "stellen_liste" }.Order(StringComparer.Ordinal),
            namen);
        Assert.DoesNotContain(namen, n => n.Contains("loesch") || n.Contains("delete") || n.Contains("sende") || n.Contains("versand"));
    }

    [Fact]
    public async Task Alle_Schreibwerkzeuge_sind_nicht_destruktiv_gekennzeichnet()
    {
        await using var t = await McpTestClient.Starten(Api(HttpStatusCode.OK, "{}"));
        var schreiben = (await t.Client.ListToolsAsync()).Where(w => w.ProtocolTool.Annotations?.ReadOnlyHint == false).ToArray();

        Assert.Equal(6, schreiben.Length);
        Assert.All(schreiben, w => Assert.False(w.ProtocolTool.Annotations!.DestructiveHint));
    }

    [Fact]
    public async Task Stelle_hinzufuegen_sendet_nur_gesetzte_Felder_und_meldet_neu()
    {
        var api = Api(HttpStatusCode.Created, Stelle);
        await using var t = await McpTestClient.Starten(api);

        var (text, fehler) = await t.Aufruf("stelle_hinzufuegen", new()
        {
            ["titel"] = "Beispiel",
            ["firma"] = "Muster AG",
            ["pensum_min"] = 80,
            ["pensum_max"] = 100,
            ["url"] = "https://example.org/x",
        });

        Assert.False(fehler);
        Assert.Equal(
            """{"titel":"Beispiel","firma":"Muster AG","pensum_min":80,"pensum_max":100,"url":"https://example.org/x"}""",
            api.Letzte.Body);
        Assert.Contains("\"neu\":true", text);
        Assert.Contains("<<<DATEN", text);
    }

    [Fact]
    public async Task Stelle_hinzufuegen_meldet_bekannte_Stelle()
    {
        await using var t = await McpTestClient.Starten(Api(HttpStatusCode.OK, Stelle));
        var (text, _) = await t.Aufruf("stelle_hinzufuegen", new() { ["titel"] = "Beispiel" });
        Assert.Contains("\"neu\":false", text);
    }

    [Theory]
    [InlineData("titel", "")]
    [InlineData("titel", "   ")]
    [InlineData("pensum_max", 101)]
    [InlineData("pensum_min", -1)]
    [InlineData("url", "javascript:alert(1)")]
    [InlineData("url", "ftp://example.org/x")]
    [InlineData("kontakt", "k")]
    public async Task Stelle_hinzufuegen_weist_ungueltige_Eingaben_ab(string name, object wert)
    {
        var api = Api(HttpStatusCode.Created, Stelle);
        await using var t = await McpTestClient.Starten(api);
        var args = new Dictionary<string, object?> { ["titel"] = "Beispiel" };
        args[name] = name == "kontakt" ? new string('x', 501) : wert;

        var (_, fehler) = await t.Aufruf("stelle_hinzufuegen", args);

        Assert.True(fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Stelle_hinzufuegen_prueft_Laengen_und_Pensum_Reihenfolge()
    {
        var api = Api(HttpStatusCode.Created, Stelle);
        await using var t = await McpTestClient.Starten(api);

        Assert.True((await t.Aufruf("stelle_hinzufuegen", new() { ["titel"] = new string('x', 301) })).Fehler);
        Assert.True((await t.Aufruf("stelle_hinzufuegen", new() { ["titel"] = "A", ["text"] = new string('x', 100_001) })).Fehler);
        Assert.True((await t.Aufruf("stelle_hinzufuegen", new() { ["titel"] = "A", ["pensum_min"] = 90, ["pensum_max"] = 50 })).Fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Match_setzen_sendet_Match_passt_und_fehlt()
    {
        var api = Api(HttpStatusCode.OK, Stelle);
        await using var t = await McpTestClient.Starten(api);

        var (text, fehler) = await t.Aufruf("match_setzen", new() { ["id"] = 7, ["match"] = 85, ["passt"] = "Erfahrung", ["fehlt"] = "Zertifikat" });

        Assert.False(fehler);
        Assert.Equal(HttpMethod.Put, api.Letzte.Anfrage.Method);
        Assert.EndsWith("/jobs/7/match", api.Letzte.Anfrage.RequestUri!.AbsolutePath);
        Assert.Equal("""{"match":85,"passt":"Erfahrung","fehlt":"Zertifikat"}""", api.Letzte.Body);
        Assert.Contains("85", text);
    }

    [Theory]
    [InlineData(101, 7)]
    [InlineData(-1, 7)]
    [InlineData(50, 0)]
    public async Task Match_setzen_prueft_Bereich_und_Nummer(int match, int id)
    {
        var api = Api(HttpStatusCode.OK, Stelle);
        await using var t = await McpTestClient.Starten(api);

        Assert.True((await t.Aufruf("match_setzen", new() { ["id"] = id, ["match"] = match })).Fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Dossier_text_ablegen_und_erzeugen()
    {
        var api = Api(HttpStatusCode.Created, Dossier);
        await using var t = await McpTestClient.Starten(api);

        var (abgelegt, f1) = await t.Aufruf("dossier_text_ablegen", new() { ["id"] = 7, ["json"] = """{"anschreiben":"Hallo"}""" });
        Assert.False(f1);
        Assert.Contains("Version 2", abgelegt);
        Assert.EndsWith("/jobs/7/dossier-text", api.Letzte.Anfrage.RequestUri!.AbsolutePath);

        var (erzeugt, f2) = await t.Aufruf("dossier_erzeugen", new() { ["id"] = 7 });
        Assert.False(f2);
        Assert.Contains("erzeugt", erzeugt);
        Assert.EndsWith("/jobs/7/dossier", api.Letzte.Anfrage.RequestUri!.AbsolutePath);
        Assert.Equal("""{"version":0}""", api.Letzte.Body);
    }

    [Theory]
    [InlineData("kein json")]
    [InlineData("[1,2]")]
    [InlineData("\"text\"")]
    [InlineData("")]
    public async Task Dossier_text_muss_ein_JSON_Objekt_sein(string json)
    {
        var api = Api(HttpStatusCode.Created, Dossier);
        await using var t = await McpTestClient.Starten(api);

        Assert.True((await t.Aufruf("dossier_text_ablegen", new() { ["id"] = 7, ["json"] = json })).Fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Dossier_text_hat_eine_Hoechstlaenge()
    {
        var api = Api(HttpStatusCode.Created, Dossier);
        await using var t = await McpTestClient.Starten(api);
        var gross = "{\"a\":\"" + new string('x', 200_000) + "\"}";

        Assert.True((await t.Aufruf("dossier_text_ablegen", new() { ["id"] = 7, ["json"] = gross })).Fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Dossier_erzeugen_meldet_nicht_eingerichtet_als_Werkzeugfehler()
    {
        await using var t = await McpTestClient.Starten(Api(HttpStatusCode.NotImplemented, """{"fehler":"Dossier ist nicht eingerichtet"}"""));
        var (text, fehler) = await t.Aufruf("dossier_erzeugen", new() { ["id"] = 7 });

        Assert.True(fehler);
        Assert.Contains("nicht eingerichtet", text);
    }

    [Fact]
    public async Task Status_setzen_sendet_Status_und_Notiz()
    {
        var api = Api(HttpStatusCode.OK, Stelle.Replace("gefunden", "beworben"));
        await using var t = await McpTestClient.Starten(api);

        var (text, fehler) = await t.Aufruf("status_setzen", new() { ["id"] = 7, ["status"] = "beworben", ["notiz"] = "per Mail" });

        Assert.False(fehler);
        Assert.Equal(HttpMethod.Patch, api.Letzte.Anfrage.Method);
        Assert.Equal("""{"status":"beworben","status_notiz":"per Mail"}""", api.Letzte.Body);
        Assert.Contains("beworben", text);
    }

    [Theory]
    [InlineData("geloescht")]
    [InlineData("gefunden,beworben")]
    [InlineData("")]
    public async Task Status_setzen_weist_unbekannte_Status_ab(string status)
    {
        var api = Api(HttpStatusCode.OK, Stelle);
        await using var t = await McpTestClient.Starten(api);

        Assert.True((await t.Aufruf("status_setzen", new() { ["id"] = 7, ["status"] = status })).Fehler);
        Assert.Empty(api.Anfragen);
    }

    [Fact]
    public async Task Notiz_haengt_mit_Datum_an_und_behaelt_alte_Notizen()
    {
        var api = new FakeHandler((a, _) => Antwort(HttpStatusCode.OK, Stelle));
        await using var t = await McpTestClient.Starten(api);

        var (_, fehler) = await t.Aufruf("notiz_hinzufuegen", new() { ["id"] = 7, ["notiz"] = "Rückruf vereinbart" });

        Assert.False(fehler);
        Assert.Equal(HttpMethod.Get, api.Anfragen[0].Anfrage.Method);
        Assert.Equal(HttpMethod.Patch, api.Anfragen[1].Anfrage.Method);
        Assert.Matches("""^\{"notizen":"alt\\n\[\d{4}-\d{2}-\d{2}\] Rückruf vereinbart"\}$""", api.Letzte.Body!.Replace("\\u00FC", "ü"));
    }

    [Fact]
    public async Task Notiz_prueft_Laenge_auch_gegen_die_bisherigen_Notizen()
    {
        var lang = Stelle.Replace("\"alt\"", "\"" + new string('x', 19_990) + "\"");
        var api = Api(HttpStatusCode.OK, lang);
        await using var t = await McpTestClient.Starten(api);

        Assert.True((await t.Aufruf("notiz_hinzufuegen", new() { ["id"] = 7, ["notiz"] = "eine ziemlich lange neue Notiz" })).Fehler);
        Assert.True((await t.Aufruf("notiz_hinzufuegen", new() { ["id"] = 7, ["notiz"] = new string('y', 2001) })).Fehler);
        Assert.Single(api.Anfragen); // nur das Lesen, nie ein Schreiben
    }

    [Fact]
    public async Task Unbekannte_Stelle_ist_ein_Werkzeugfehler()
    {
        await using var t = await McpTestClient.Starten(Api(HttpStatusCode.NotFound, """{"fehler":"Nicht gefunden"}"""));
        var (text, fehler) = await t.Aufruf("match_setzen", new() { ["id"] = 99, ["match"] = 50 });

        Assert.True(fehler);
        Assert.Contains("Nicht gefunden", text);
    }
}
