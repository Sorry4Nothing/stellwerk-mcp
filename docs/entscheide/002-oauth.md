# 002: Anmeldung per OAuth, Pocket ID als Aussteller

Status: umgesetzt und mit Tests belegt (Server-Seite). Das Zusammenspiel mit einem echten Pocket ID und Claude ist noch nicht live geprüft, siehe «Ungeprüft».

## Was Claude als Connector verlangt

Quelle: Dokumentation «Build an MCP server for Claude» und «Authentication for connectors» (claude.com/docs/connectors/building).

- Streamable HTTP, Spezifikationen 2025-03-26, 2025-06-18 und 2025-11-25 der MCP-Autorisierung.
- Unangemeldete Anfragen: **401** mit `WWW-Authenticate: Bearer resource_metadata="..."`. Ein Header bei 200 zählt nicht.
- Metadaten der geschützten Ressource (RFC 9728): `resource` muss genau der URL entsprechen, die in Claude eingegeben wird (mit Pfad). Claude nutzt nur den **ersten** Eintrag von `authorization_servers`.
- Der Authorization Server liefert RFC-8414- oder OIDC-Discovery-Metadaten und muss von Anthropics ausgehenden Adressen aus erreichbar sein.
- Client-Identität: Dynamic Client Registration (DCR), oder Client ID Metadata Document (CIMD, nur wenn die Metadaten `client_id_metadata_document_supported: true` und `none` in `token_endpoint_auth_methods_supported` ausweisen), oder bei eigenen (Custom) Connectoren ein vorab angelegter OAuth-Client, dessen Client-ID im Dialog des Connectors eingetragen wird.
- Redirect-URI `https://claude.ai/api/mcp/auth_callback` (claude.ai, Desktop, Mobil) und Loopback ohne Port-Vergleich für Claude Code.
- PKCE mit S256 immer. Refresh-Tokens werden bei Public Clients rotiert, ungültige mit `invalid_grant`. Der Token-Endpunkt nimmt `application/x-www-form-urlencoded`. Discovery, Registrierung und Token-Endpunkt antworten innerhalb von 10 Sekunden.

## Was Pocket ID kann

Quelle: Dokumentation von Pocket ID (pocket-id.org/docs: OIDC-Endpunkte, «Protect your own API», «Client ID metadata documents»).

| Anforderung | Pocket ID |
|---|---|
| OIDC-Discovery und RFC 8414 | Ja: `/.well-known/openid-configuration`, `/.well-known/oauth-authorization-server`, `/.well-known/jwks.json` |
| PKCE S256 | Ja (S256 und plain) |
| Public Clients (`none`) | Ja |
| Refresh-Token mit Rotation, `invalid_grant` | Ja (alter Token noch eine Minute gültig) |
| Access-Token als JWT mit `aud` | Ja, mit der Funktion «APIs»: Der Parameter `resource` wird als `aud` ins Token geschrieben. `sub` ist die Benutzer-ID. |
| CIMD | Ja (Entwurf 03), muss unter «Features» eingeschaltet und die Client-URL in der Liste erlaubter Dokumente eingetragen werden |
| **DCR (RFC 7591)** | **Nein**, in der Dokumentation kein `registration_endpoint` |
| Vorab angelegter Client | Ja (Administration, Clients) |

Ergebnis: Pocket ID reicht für ein Konto, **ohne DCR**. Zwei Wege bleiben:

1. **Vorab angelegter Client** (sicher, mit etwas Handarbeit): In Pocket ID einen Client anlegen (Redirect `https://claude.ai/api/mcp/auth_callback`, Public Client oder mit Secret), die Client-ID in Claude beim Hinzufügen des Connectors unter den erweiterten Einstellungen eintragen. Für ein einziges Konto ist das zumutbar.
2. **CIMD** (ohne Handarbeit, falls es zusammenpasst): Hängt davon ab, ob Pocket ID die Werte `client_id_metadata_document_supported` und `none` in den Metadaten ausweist und die Client-URL von Claude erlaubt ist. Nicht geprüft.

Einrichtung der API in Pocket ID: «APIs» einschalten, API mit der Resource-URI **genau gleich `MCP_PUBLIC_URL`** anlegen (die Resource-URI lässt sich nachträglich nicht ändern), dem Client Zugriff «Im Auftrag von Personen» geben. Optional einen Permission-Key anlegen und in `OAUTH_SCOPE` eintragen.

## Umsetzung im Server

- `Microsoft.AspNetCore.Authentication.JwtBearer` (kein eigener Krypto-Code, SR-03). Geprüft werden immer Signatur (Schlüssel aus dem JWKS des Ausstellers), `iss`, `aud`, Ablauf (30 Sekunden Toleranz). Erlaubte Algorithmen: RS, PS und ES, nie `none` und nie HMAC (SR-07). Getestet: falsche Zielgruppe, falscher Aussteller, abgelaufen, fremde Signatur (auch mit gleicher Schlüssel-Id), `alg: none`, HMAC mit beliebigem Schlüssel.
- Nur ein Konto: Der Claim `sub` muss `OAUTH_ALLOWED_SUB` entsprechen, sonst 403 (und Logeintrag ohne Token, SR-52). Optional muss das Token den Scope `OAUTH_SCOPE` tragen.
- `/mcp` verlangt die Richtlinie «Konto». `/health` und die Metadaten sind offen.
- 401 mit `WWW-Authenticate: Bearer resource_metadata="<MCP_PUBLIC_URL ohne Pfad>/.well-known/oauth-protected-resource"`, aufgebaut aus der Konfiguration, nicht aus Weiterleitungs-Kopfzeilen (getestet).
- Metadaten (`/.well-known/oauth-protected-resource`, auch mit Pfad `/mcp`) liefert der Server unabhängig vom Host. Das SDK allein antwortet nur bei passender Host-Kopfzeile, ein Tunnel, der den Host umschreibt, würde sonst die Anmeldung brechen.
- Konfiguration nur aus der Umgebung: `OAUTH_ISSUER`, `MCP_PUBLIC_URL`, `OAUTH_ALLOWED_SUB`, optional `OAUTH_SCOPE`. Keine Domain im Repo. Alles https.

## Austauschbarer Aussteller

Der Server kennt nur die Adresse des Ausstellers. Jeder OIDC-Anbieter, der JWT-Access-Tokens mit `aud` gleich der MCP-Adresse ausstellt (Keycloak, Authentik, Zitadel und andere), geht ohne Codeänderung. `OAUTH_ISSUER` muss genau dem Claim `iss` entsprechen (Schrägstrich am Ende beachten).

## Lücken, ehrlich

- **Kein DCR bei Pocket ID.** Heisst: Connector in Claude mit vorab angelegtem Client, oder CIMD, falls es funktioniert.
- **Opake Tokens** (kein JWT) werden nicht unterstützt. Das wäre eine Introspection; Pocket ID rät selbst davon ab (Introspection nur für den ausstellenden Client).
- **Ungeprüft:** Ablauf mit einer echten Pocket-ID-Instanz und mit Claude (Discovery gegen den echten Aussteller, `resource` im Token, Refresh, Redirect `claude.ai/api/mcp/auth_callback`), ob Pocket ID `code_challenge_methods_supported` und die CIMD-Felder in der Discovery ausweist, und ob der Aussteller von Anthropics Adressen aus erreichbar ist (er muss es sein). Die Tests prüfen die Server-Seite mit einem Test-Aussteller ohne Netz.

## Betriebsregel

**Ohne funktionierende Anmeldung geht nichts online.**

- Der Server startet nicht, wenn eine der Anmelde-Variablen fehlt. Es gibt keinen Schalter, der die Anmeldung abstellt (auch nicht für lokale Tests: Ein Tunnel auf `localhost` würde ihn umgehen).
- Den Weg nach aussen (Tunnel, Funnel) erst öffnen, nachdem `curl -i <MCP_PUBLIC_URL>` mit **401** und `resource_metadata` antwortet und ein Anmeldeversuch aus Claude klappt.
- Fällt Pocket ID aus, antwortet `/mcp` mit 401 (kein offener Zugang). Dann den Tunnel nicht abbauen, es reicht, zu warten oder den Aussteller zu wechseln.
