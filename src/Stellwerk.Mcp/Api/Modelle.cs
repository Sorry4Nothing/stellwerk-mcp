namespace Stellwerk.Mcp.Api;

// Spiegel der Schemas in openapi.yaml (Stellwerk-Repo). Die JSON-Namen sind snake_case.

/// <summary>Erlaubte Status einer Stelle (Schema «Status»).</summary>
public static class StatusWerte
{
    public static readonly IReadOnlyList<string> Alle =
        ["gefunden", "dossier_bereit", "beworben", "antwort", "gespraech", "zusage", "absage", "passt_nicht"];
}

public sealed record Fundort(long Id, long JobId, long QuelleId, string? Url, DateTimeOffset ErstmalsGesehen, DateTimeOffset ZuletztGesehen);

public sealed record Verlauf(long Id, long JobId, string? Von, string? Nach, DateTimeOffset Zeit, string? Notiz);

public sealed record Dossier(long Id, long JobId, int Version, string? Json, DateTimeOffset Erstellt);

/// <summary>Stelle. <c>Verlauf</c> und <c>Dossiers</c> füllt nur das Lesen einer einzelnen Stelle.</summary>
public sealed record Job(
    long Id,
    string Titel,
    string? Firma,
    bool IstVermittler,
    string? Ort,
    int PensumMin,
    int PensumMax,
    string? Text,
    string? Kontakt,
    string? Bewerbungsweg,
    DateTimeOffset ErstmalsGesehen,
    DateTimeOffset ZuletztGesehen,
    bool Abgelaufen,
    string? Vorfilter,
    string? VorfilterGrund,
    int? Match,
    string? Passt,
    string? Fehlt,
    string Status,
    string? Notizen,
    DateTimeOffset? BeworbenAm,
    DateTimeOffset? AntwortAm,
    DateTimeOffset? GespraechAm,
    string? GespraechOrt,
    IReadOnlyList<Fundort>? Fundorte,
    IReadOnlyList<Verlauf>? Verlauf,
    IReadOnlyList<Dossier>? Dossiers);

/// <summary>Filter für die Liste. Null = nicht filtern.</summary>
public sealed record StellenFilter(
    string? Status = null,
    int? MinMatch = null,
    string? Suche = null,
    bool NurOffene = false,
    string? Sortierung = null,
    int? Limit = null,
    int? Offset = null);

/// <summary>Neue Stelle (Schema «StelleEingabe»).</summary>
public sealed record StelleEingabe(
    string Titel,
    string? Firma = null,
    bool? IstVermittler = null,
    string? Ort = null,
    int? PensumMin = null,
    int? PensumMax = null,
    string? Text = null,
    string? Kontakt = null,
    string? Bewerbungsweg = null,
    string? Url = null);

/// <summary>Änderung an einer Stelle (Schema «JobPatch», hier nur Status und Notizen).</summary>
public sealed record JobPatch(string? Status = null, string? StatusNotiz = null, string? Notizen = null);

public sealed record MatchEingabe(int Match, string? Passt = null, string? Fehlt = null);

/// <summary>Ergebnis von «Stelle hinzufügen»: Neu oder bereits bekannt (dann kam ein Fundort dazu).</summary>
public sealed record AnlegenErgebnis(Job Stelle, bool IstNeu);
