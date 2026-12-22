using System.Net;

namespace Stellwerk.Mcp.Api;

/// <summary>
/// Fehler beim Aufruf der Stellwerk-API. <c>Message</c> ist der Text der API
/// (<c>{"fehler":"..."}</c>) oder ein fester Text, nie Roh-Antworten oder Token.
/// </summary>
public sealed class StellwerkApiException(HttpStatusCode? status, string message, Exception? inner = null)
    : Exception(message, inner)
{
    /// <summary>Null, wenn die API gar nicht geantwortet hat (Netz, Zeitlimit).</summary>
    public HttpStatusCode? Status { get; } = status;

    public bool NichtGefunden => Status == HttpStatusCode.NotFound;
}
