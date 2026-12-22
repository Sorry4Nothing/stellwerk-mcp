# 001: Offizielles C#-SDK für den MCP-Server

Status: entschieden, Stand Dezember 2026.

## Frage

Reicht das offizielle C#-SDK (`ModelContextProtocol.AspNetCore`), oder wechseln wir auf Go?
Gebraucht werden Streamable HTTP und eine Anmeldung nach der MCP-Autorisierung (OAuth 2.1, geschützte Ressource mit Metadaten und Bearer-Token-Prüfung).

## Befund

| Anforderung | Ergebnis |
|---|---|
| Streamable HTTP | Ja. `AddMcpServer().WithHttpTransport()` und `MapMcp("/mcp")`. Ein Test schickt `initialize` per POST und bekommt die Server-Antwort (`GrundgeruestTests`). Wir laufen ohne Sitzungen (`HttpServerSessionMode.Stateless`), weil die Werkzeuge nur antworten und nichts an den Client pushen. |
| Protected Resource Metadata (RFC 9728) | Ja. `AddAuthentication().AddMcp(...)` registriert den `McpAuthenticationHandler`, der `/.well-known/oauth-protected-resource` ausliefert und bei fehlender Anmeldung mit 401 und `WWW-Authenticate: Bearer resource_metadata="..."` antwortet. Praktisch geprüft in Issue 5, siehe [002](002-oauth.md). |
| Bearer-Token-Prüfung | Über den Standard von ASP.NET Core (`Microsoft.AspNetCore.Authentication.JwtBearer`), `MapMcp().RequireAuthorization()`. Das SDK bringt keine eigene Token-Prüfung mit und braucht auch keine. |
| Werkzeuge | Attribute `[McpServerTool]` und `[Description]`, Eingabe-Schema (JSON Schema) wird aus den Parametern erzeugt. |
| Version | 2.5.0 (stabil), .NET 10, Apache-2.0-Lizenz, Repository `modelcontextprotocol/csharp-sdk`. |

## Entscheid

Das SDK reicht. Kein Wechsel auf Go.

## Abhängigkeiten (SR-60 bis SR-63)

- `ModelContextProtocol.AspNetCore`: das offizielle SDK, Paketname gegen nuget.org und das GitHub-Repo `modelcontextprotocol/csharp-sdk` geprüft.
- `Microsoft.AspNetCore.Mvc.Testing`: nur in den Tests, offizielles Microsoft-Paket.
- Wiederherstellung nur mit `packages.lock.json` (`--locked-mode` in CI und im Dockerfile).
