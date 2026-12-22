using System.Net;
using Stellwerk.Mcp.Api;

namespace Stellwerk.Mcp.Tests;

public class StellwerkApiTests
{
    const string StelleJson = """
        {"id":7,"titel":"Beispiel-Stelle","firma":"Muster AG","ist_vermittler":false,"ort":"Beispielstadt",
         "pensum_min":80,"pensum_max":100,"text":"Inserat","status":"gefunden","match":null,
         "erstmals_gesehen":"2026-01-02T03:04:05Z","zuletzt_gesehen":"2026-01-03T03:04:05Z",
         "fundorte":[{"id":1,"job_id":7,"quelle_id":2,"url":"https://example.org/x","erstmals_gesehen":"2026-01-02T03:04:05Z","zuletzt_gesehen":"2026-01-02T03:04:05Z"}],
         "verlauf":[{"id":1,"job_id":7,"von":"","nach":"gefunden","zeit":"2026-01-02T03:04:05Z","notiz":""}],
         "dossiers":[]}
        """;

    [Fact]
    public async Task Stelle_lesen_schickt_Token_und_liest_Felder()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, StelleJson);
        var job = await fake.Client("geheim-123").StelleAsync(7);

        Assert.Equal("http://stellwerk.test/api/v1/jobs/7", fake.Letzte.Anfrage.RequestUri!.ToString());
        Assert.Equal("Bearer geheim-123", fake.Letzte.Anfrage.Headers.Authorization!.ToString());
        Assert.Equal("Beispiel-Stelle", job.Titel);
        Assert.Equal(80, job.PensumMin);
        Assert.Null(job.Match);
        Assert.Single(job.Fundorte!);
        Assert.Equal("gefunden", job.Verlauf![0].Nach);
    }

    [Fact]
    public async Task Liste_baut_die_Abfrage_aus_dem_Filter()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, "[]");
        await fake.Client().StellenAsync(new StellenFilter("gefunden", 60, "c# & mehr", true, "neu", 20, null));

        Assert.Equal(
            "/api/v1/jobs?status=gefunden&min_match=60&suche=c%23%20%26%20mehr&offen=1&sortierung=neu&limit=20",
            fake.Letzte.Anfrage.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Liste_ohne_Filter_hat_keine_Abfrage()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, "[]");
        await fake.Client().StellenAsync(new StellenFilter());

        Assert.Equal("/api/v1/jobs", fake.Letzte.Anfrage.RequestUri!.PathAndQuery);
    }

    [Fact]
    public async Task Anlegen_unterscheidet_neu_und_bekannt()
    {
        var neu = FakeHandler.Json(HttpStatusCode.Created, StelleJson);
        var bekannt = FakeHandler.Json(HttpStatusCode.OK, StelleJson);

        var a = await neu.Client().AnlegenAsync(new StelleEingabe("Beispiel-Stelle", Firma: "Muster AG"));
        var b = await bekannt.Client().AnlegenAsync(new StelleEingabe("Beispiel-Stelle"));

        Assert.True(a.IstNeu);
        Assert.False(b.IstNeu);
        // Nicht gesetzte Felder werden nicht gesendet, Namen sind snake_case.
        Assert.Equal("""{"titel":"Beispiel-Stelle","firma":"Muster AG"}""", neu.Letzte.Body);
    }

    [Fact]
    public async Task Match_und_Patch_und_Dossier_nutzen_die_richtigen_Routen()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, StelleJson);
        var api = fake.Client();

        await api.MatchSetzenAsync(7, new MatchEingabe(85, "Erfahrung", "Zertifikat"));
        Assert.Equal(HttpMethod.Put, fake.Letzte.Anfrage.Method);
        Assert.EndsWith("/jobs/7/match", fake.Letzte.Anfrage.RequestUri!.AbsolutePath);
        Assert.Equal("""{"match":85,"passt":"Erfahrung","fehlt":"Zertifikat"}""", fake.Letzte.Body);

        await api.AendernAsync(7, new JobPatch(Status: "beworben", StatusNotiz: "per Mail"));
        Assert.Equal(HttpMethod.Patch, fake.Letzte.Anfrage.Method);
        Assert.Equal("""{"status":"beworben","status_notiz":"per Mail"}""", fake.Letzte.Body);

        var dossier = FakeHandler.Json(HttpStatusCode.Created, """{"id":1,"job_id":7,"version":2,"json":"{}","erstellt":"2026-01-02T03:04:05Z"}""");
        var d = await dossier.Client().DossierTextAblegenAsync(7, """{"anschreiben":"Hallo"}""");
        Assert.Equal(2, d.Version);
        Assert.Equal("""{"json":"{\u0022anschreiben\u0022:\u0022Hallo\u0022}"}""", dossier.Letzte.Body);

        await dossier.Client().DossierErzeugenAsync(7, null);
        Assert.Equal(HttpMethod.Post, dossier.Letzte.Anfrage.Method);
        Assert.EndsWith("/jobs/7/dossier", dossier.Letzte.Anfrage.RequestUri!.AbsolutePath);
        Assert.Equal("""{"version":0}""", dossier.Letzte.Body);
    }

    [Fact]
    public async Task Profil_und_Stammdaten_liefern_den_Text()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, """{"text":"# Profil"}""");
        Assert.Equal("# Profil", await fake.Client().ProfilAsync());
        Assert.EndsWith("/profile", fake.Letzte.Anfrage.RequestUri!.AbsolutePath);
        await fake.Client().StammdatenAsync();
        Assert.EndsWith("/stammdaten", fake.Letzte.Anfrage.RequestUri!.AbsolutePath);
    }

    [Fact]
    public async Task Fehler_der_API_werden_mit_Status_und_Text_gemeldet()
    {
        var fake = FakeHandler.Json(HttpStatusCode.UnprocessableEntity, """{"fehler":"Ungültiger Status"}""");
        var e = await Assert.ThrowsAsync<StellwerkApiException>(() => fake.Client().AendernAsync(1, new JobPatch("x")));

        Assert.Equal(HttpStatusCode.UnprocessableEntity, e.Status);
        Assert.Equal("Ungültiger Status", e.Message);
    }

    [Theory]
    [InlineData(HttpStatusCode.NotFound, "<html>kaputt</html>", "Nicht gefunden.")]
    [InlineData(HttpStatusCode.Unauthorized, "", "Die Stellwerk-API lehnt das Token ab.")]
    [InlineData(HttpStatusCode.InternalServerError, "Stacktrace ...", "Die Stellwerk-API meldet einen Fehler (500).")]
    public async Task Fehler_ohne_API_Form_geben_feste_Texte_und_keine_Rohdaten(HttpStatusCode status, string body, string erwartet)
    {
        var fake = new FakeHandler((_, _) => new HttpResponseMessage(status) { Content = new StringContent(body) });
        var e = await Assert.ThrowsAsync<StellwerkApiException>(() => fake.Client("geheim-123").StelleAsync(1));

        Assert.Equal(erwartet, e.Message);
        Assert.DoesNotContain("geheim-123", e.ToString());
    }

    [Fact]
    public async Task Netzfehler_und_ungueltige_Antwort_werden_sauber_gemeldet()
    {
        var netz = new FakeHandler((_, _) => throw new HttpRequestException("connect ECONNREFUSED 10.0.0.1"));
        var e1 = await Assert.ThrowsAsync<StellwerkApiException>(() => netz.Client().ProfilAsync());
        Assert.Null(e1.Status);
        Assert.DoesNotContain("10.0.0.1", e1.Message);

        var kaputt = FakeHandler.Json(HttpStatusCode.OK, "{nicht json");
        var e2 = await Assert.ThrowsAsync<StellwerkApiException>(() => kaputt.Client().ProfilAsync());
        Assert.Equal("Die Antwort der Stellwerk-API ist ungültig.", e2.Message);
    }

    [Fact]
    public async Task Zeitlimit_wird_als_Fehler_gemeldet_Abbruch_des_Aufrufers_bleibt_Abbruch()
    {
        var haengt = new FakeHandler((_, _) => throw new TaskCanceledException("Zeitlimit"));
        var e = await Assert.ThrowsAsync<StellwerkApiException>(() => haengt.Client().ProfilAsync());
        Assert.Contains("Zeitlimit", e.Message);

        using var abbruch = new CancellationTokenSource();
        await abbruch.CancelAsync();
        var nie = new FakeHandler((_, _) => throw new OperationCanceledException(abbruch.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => nie.Client().ProfilAsync(abbruch.Token));
    }

    [Fact]
    public async Task Client_aus_der_Registrierung_nutzt_Adresse_und_Token_der_Einstellungen()
    {
        var fake = FakeHandler.Json(HttpStatusCode.OK, """{"text":"x"}""");
        using var server = new TestServer(
            new(TestServer.Standard) { ["STELLWERK_API_URL"] = "http://stellwerk.test/api/v1", ["STELLWERK_API_TOKEN"] = "aus-einstellungen" },
            dienste => dienste.AddHttpClient<IStellwerkApi, StellwerkApi>().ConfigurePrimaryHttpMessageHandler(() => fake));
        _ = server.CreateClient();

        var api = server.Services.GetRequiredService<IStellwerkApi>();
        await api.ProfilAsync();

        Assert.Equal("http://stellwerk.test/api/v1/profile", fake.Letzte.Anfrage.RequestUri!.ToString());
        Assert.Equal("Bearer aus-einstellungen", fake.Letzte.Anfrage.Headers.Authorization!.ToString());
    }
}
