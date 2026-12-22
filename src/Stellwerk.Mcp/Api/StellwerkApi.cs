using System.Net;
using System.Net.Http.Json;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace Stellwerk.Mcp.Api;

/// <summary>Typisierter HTTP-Client für die Stellwerk-API (openapi.yaml).</summary>
public sealed class StellwerkApi(HttpClient http) : IStellwerkApi
{
    /// <summary>Zeitlimit für normale Aufrufe. Das Erzeugen von Word und PDF darf länger dauern.</summary>
    public static readonly TimeSpan Zeitlimit = TimeSpan.FromSeconds(30);
    public static readonly TimeSpan ZeitlimitDossier = TimeSpan.FromSeconds(120);

    static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web)
    {
        PropertyNamingPolicy = JsonNamingPolicy.SnakeCaseLower,
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
    };

    public async Task<IReadOnlyList<Job>> StellenAsync(StellenFilter f, CancellationToken ct = default)
    {
        var abfrage = new List<string>();
        void Dazu(string name, string? wert)
        {
            if (!string.IsNullOrEmpty(wert))
            {
                abfrage.Add($"{name}={Uri.EscapeDataString(wert)}");
            }
        }

        Dazu("status", f.Status);
        Dazu("min_match", f.MinMatch?.ToString());
        Dazu("suche", f.Suche);
        Dazu("offen", f.NurOffene ? "1" : null);
        Dazu("sortierung", f.Sortierung);
        Dazu("limit", f.Limit?.ToString());
        Dazu("offset", f.Offset?.ToString());

        var pfad = abfrage.Count == 0 ? "jobs" : "jobs?" + string.Join('&', abfrage);
        return await Senden<List<Job>>(HttpMethod.Get, pfad, null, Zeitlimit, ct);
    }

    public Task<Job> StelleAsync(long id, CancellationToken ct = default) =>
        Senden<Job>(HttpMethod.Get, $"jobs/{id}", null, Zeitlimit, ct);

    public async Task<AnlegenErgebnis> AnlegenAsync(StelleEingabe eingabe, CancellationToken ct = default)
    {
        var (status, job) = await SendenMitStatus<Job>(HttpMethod.Post, "jobs", eingabe, Zeitlimit, ct);
        return new AnlegenErgebnis(job, status == HttpStatusCode.Created);
    }

    public Task<Job> AendernAsync(long id, JobPatch patch, CancellationToken ct = default) =>
        Senden<Job>(HttpMethod.Patch, $"jobs/{id}", patch, Zeitlimit, ct);

    public Task<Job> MatchSetzenAsync(long id, MatchEingabe eingabe, CancellationToken ct = default) =>
        Senden<Job>(HttpMethod.Put, $"jobs/{id}/match", eingabe, Zeitlimit, ct);

    public Task<Dossier> DossierTextAblegenAsync(long id, string json, CancellationToken ct = default) =>
        Senden<Dossier>(HttpMethod.Put, $"jobs/{id}/dossier-text", new { json }, Zeitlimit, ct);

    public Task<Dossier> DossierErzeugenAsync(long id, int? version, CancellationToken ct = default) =>
        Senden<Dossier>(HttpMethod.Post, $"jobs/{id}/dossier", new { version = version ?? 0 }, ZeitlimitDossier, ct);

    public async Task<string> ProfilAsync(CancellationToken ct = default) =>
        (await Senden<Textdatei>(HttpMethod.Get, "profile", null, Zeitlimit, ct)).Text ?? "";

    public async Task<string> StammdatenAsync(CancellationToken ct = default) =>
        (await Senden<Textdatei>(HttpMethod.Get, "stammdaten", null, Zeitlimit, ct)).Text ?? "";

    sealed record Textdatei(string? Text);

    sealed record FehlerAntwort(string? Fehler);

    async Task<T> Senden<T>(HttpMethod methode, string pfad, object? body, TimeSpan zeitlimit, CancellationToken ct) =>
        (await SendenMitStatus<T>(methode, pfad, body, zeitlimit, ct)).Inhalt;

    async Task<(HttpStatusCode Status, T Inhalt)> SendenMitStatus<T>(
        HttpMethod methode, string pfad, object? body, TimeSpan zeitlimit, CancellationToken ct)
    {
        using var anfrage = new HttpRequestMessage(methode, pfad);
        if (body is not null)
        {
            anfrage.Content = JsonContent.Create(body, options: Json);
        }

        using var limit = CancellationTokenSource.CreateLinkedTokenSource(ct);
        limit.CancelAfter(zeitlimit);

        try
        {
            using var antwort = await http.SendAsync(anfrage, limit.Token);
            if (!antwort.IsSuccessStatusCode)
            {
                throw new StellwerkApiException(antwort.StatusCode, await FehlerTextAsync(antwort, limit.Token));
            }

            var inhalt = await antwort.Content.ReadFromJsonAsync<T>(Json, limit.Token)
                ?? throw new StellwerkApiException(antwort.StatusCode, "Leere Antwort der Stellwerk-API.");
            return (antwort.StatusCode, inhalt);
        }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested)
        {
            throw new StellwerkApiException(null, "Zeitlimit: Die Stellwerk-API hat nicht rechtzeitig geantwortet.");
        }
        catch (HttpRequestException e)
        {
            // Innere Ausnahme nur fürs Server-Log, die Meldung enthält keine Adresse.
            throw new StellwerkApiException(null, "Die Stellwerk-API ist nicht erreichbar.", e);
        }
        catch (JsonException e)
        {
            throw new StellwerkApiException(null, "Die Antwort der Stellwerk-API ist ungültig.", e);
        }
    }

    /// <summary>Text aus <c>{"fehler":"..."}</c>, sonst ein fester Text nach Status.</summary>
    static async Task<string> FehlerTextAsync(HttpResponseMessage antwort, CancellationToken ct)
    {
        try
        {
            var fehler = await antwort.Content.ReadFromJsonAsync<FehlerAntwort>(Json, ct);
            if (!string.IsNullOrWhiteSpace(fehler?.Fehler))
            {
                return fehler.Fehler;
            }
        }
        catch (JsonException)
        {
            // Keine API-Fehlerform: fester Text.
        }

        return antwort.StatusCode switch
        {
            HttpStatusCode.Unauthorized => "Die Stellwerk-API lehnt das Token ab.",
            HttpStatusCode.NotFound => "Nicht gefunden.",
            _ => $"Die Stellwerk-API meldet einen Fehler ({(int)antwort.StatusCode}).",
        };
    }
}
