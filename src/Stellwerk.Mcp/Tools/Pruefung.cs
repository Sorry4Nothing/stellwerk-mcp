using ModelContextProtocol;
using Stellwerk.Mcp.Api;

namespace Stellwerk.Mcp.Tools;

/// <summary>Prüfung der Eingaben, bevor sie an die API gehen. Fehler sind Werkzeugfehler mit klarem Text.</summary>
public static class Pruefung
{
    public static long Id(long id) =>
        id >= 1 ? id : throw new McpException("id muss eine ganze Zahl ab 1 sein.");

    public static string? Status(string? status)
    {
        if (string.IsNullOrWhiteSpace(status))
        {
            return null;
        }

        var teile = status.Split(',', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries);
        var falsch = teile.FirstOrDefault(t => !StatusWerte.Alle.Contains(t));
        return falsch is null
            ? string.Join(',', teile)
            : throw new McpException($"Unbekannter Status «{falsch}». Erlaubt: {string.Join(", ", StatusWerte.Alle)}.");
    }

    public static int Match(int match, string name = "match") =>
        match is >= 0 and <= 100 ? match : throw new McpException($"{name} muss zwischen 0 und 100 liegen.");

    /// <summary>Text mit Höchstlänge. Leer wird zu null.</summary>
    public static string? Text(string? text, int maxZeichen, string name)
    {
        if (string.IsNullOrWhiteSpace(text))
        {
            return null;
        }

        return text.Length <= maxZeichen ? text : throw new McpException($"{name} ist zu lang (höchstens {maxZeichen} Zeichen).");
    }

    public static string PflichtText(string? text, int maxZeichen, string name) =>
        Text(text, maxZeichen, name) ?? throw new McpException($"{name} fehlt.");

    public static int? Prozent(int? wert, string name) =>
        wert is null || wert is >= 0 and <= 100 ? wert : throw new McpException($"{name} muss zwischen 0 und 100 liegen.");
}
