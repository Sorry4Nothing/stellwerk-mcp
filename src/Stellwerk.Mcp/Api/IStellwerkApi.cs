namespace Stellwerk.Mcp.Api;

/// <summary>Zugriff auf die Stellwerk-API. Die einzige Verbindung zu den Daten, nie die Datenbank.</summary>
public interface IStellwerkApi
{
    Task<IReadOnlyList<Job>> StellenAsync(StellenFilter filter, CancellationToken ct = default);

    Task<Job> StelleAsync(long id, CancellationToken ct = default);

    Task<AnlegenErgebnis> AnlegenAsync(StelleEingabe eingabe, CancellationToken ct = default);

    Task<Job> AendernAsync(long id, JobPatch patch, CancellationToken ct = default);

    Task<Job> MatchSetzenAsync(long id, MatchEingabe eingabe, CancellationToken ct = default);

    Task<Dossier> DossierTextAblegenAsync(long id, string json, CancellationToken ct = default);

    /// <summary>Erzeugt Word und PDF. <paramref name="version"/> 0 oder null = neueste.</summary>
    Task<Dossier> DossierErzeugenAsync(long id, int? version, CancellationToken ct = default);

    Task<string> ProfilAsync(CancellationToken ct = default);

    Task<string> StammdatenAsync(CancellationToken ct = default);
}
