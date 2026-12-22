# Zugriff von aussen

Claude muss den MCP-Server aus dem Internet erreichen. Der Server läuft zu Hause, deshalb braucht es einen Weg nach aussen, der **keine Portweiterleitung am Router** verlangt. Dafür gibt es zwei Möglichkeiten: Cloudflare Tunnel oder Tailscale Funnel.

Alle Namen unten sind Platzhalter (`mcp.example.org`, `<knoten>.<tailnet>.ts.net`). Echte Adressen, Tunnel-Tokens und Schlüssel gehören nur in `.env` oder in die Verwaltung des Anbieters, nie ins Repository.

## Grundsätze

- **Eigener Port.** Der MCP-Server hört auf `MCP_PORT` (Standard 8081), getrennt vom Dashboard von Stellwerk (Standard 8080). Das Dashboard hat keine Anmeldung und wird nie nach aussen veröffentlicht.
- **Nur dieser Port geht nach aussen.** Das Beispiel in `compose.example.yml` bindet ihn an `127.0.0.1`. Der Tunnel läuft auf demselben Rechner und spricht den Server über `localhost` an.
- **Keine Portweiterleitung am Router.** Beide Wege bauen die Verbindung nach aussen auf.
- **Die Anmeldung kommt zuerst.** Erst wenn `/mcp` ohne Token mit 401 antwortet (siehe unten) und die OAuth-Einrichtung steht ([002](entscheide/002-oauth.md)), wird der Weg nach aussen geöffnet. Ohne funktionierende Anmeldung geht nichts online.
- **Die öffentliche Adresse muss zu `MCP_PUBLIC_URL` passen.** Dort steht die Adresse mit Pfad, genau so, wie sie in Claude eingegeben wird, zum Beispiel `https://mcp.example.org/mcp`.

## Variante A: Cloudflare Tunnel (wenn eine Domain bei Cloudflare liegt)

Voraussetzung: Eine Domain, deren DNS bei Cloudflare liegt, und `cloudflared` auf dem Rechner des Servers.

Mit einem lokal verwalteten Tunnel (Tunnel anlegen und DNS-Eintrag setzen, siehe Cloudflare-Dokumentation «Create a locally-managed tunnel») sieht `config.yml` so aus:

```yaml
tunnel: <TUNNEL-UUID>
credentials-file: /etc/cloudflared/<TUNNEL-UUID>.json

ingress:
  - hostname: mcp.example.org
    service: http://localhost:8081
  # Pflicht: alles andere abweisen
  - service: http_status:404
```

Hinweise:

- Der Eintrag zeigt nur auf den MCP-Port. Das Dashboard bekommt keinen Eintrag.
- Die `credentials-file` ist ein Geheimnis. Sie liegt ausserhalb des Repositorys und ist für niemand sonst lesbar.
- Der Server liefert die Metadaten der Anmeldung unabhängig von der Host-Kopfzeile aus. Ein Proxy, der den Host umschreibt, bricht die Anmeldung also nicht.
- Wer die Verwaltung im Browser bevorzugt, kann stattdessen einen im Cloudflare-Dashboard verwalteten Tunnel mit Token verwenden. Der Token ist ein Geheimnis und gehört nur in `.env`.

Diese Anleitung ist nicht auf einer echten Domain ausprobiert.

## Variante B: Tailscale Funnel (ohne eigene Domain)

Voraussetzung: Tailscale auf dem Rechner, Funnel im Tailnet erlaubt (Einstellung in der Tailscale-Verwaltung) und HTTPS für das Tailnet aktiviert.

```sh
tailscale funnel --bg 8081     # den MCP-Port veröffentlichen
tailscale funnel status        # prüfen, was veröffentlicht ist
tailscale funnel --bg 8081 off # wieder abschalten
```

Die öffentliche Adresse ist `https://<knoten>.<tailnet>.ts.net/`, der MCP-Endpunkt also `https://<knoten>.<tailnet>.ts.net/mcp`. Das ist der Wert für `MCP_PUBLIC_URL`. Funnel erlaubt als öffentliche Ports 443, 8443 und 10000 und leitet nur an `127.0.0.1` weiter, deshalb die Bindung des Containers an `127.0.0.1`.

Auch diese Anleitung ist nicht auf einem echten Tailnet ausprobiert.

## Prüfen, bevor Claude verbunden wird

Von einem Rechner **ausserhalb** des Heimnetzes (zum Beispiel über das Mobilnetz):

```sh
# 1. Ohne Token muss 401 kommen, mit Hinweis auf die Metadaten
curl -i -X POST https://mcp.example.org/mcp -H 'Content-Type: application/json' -d '{}'
#    erwartet: HTTP/1.1 401 und
#    WWW-Authenticate: Bearer resource_metadata="https://mcp.example.org/.well-known/oauth-protected-resource"

# 2. Die Metadaten sind offen und nennen den Aussteller
curl -s https://mcp.example.org/.well-known/oauth-protected-resource

# 3. Der Aussteller (Pocket ID) ist von aussen erreichbar
curl -s <OAUTH_ISSUER>/.well-known/openid-configuration

# 4. Die Stellwerk-API ist von aussen NICHT erreichbar (muss scheitern oder 404 geben)
curl -m 5 -i https://mcp.example.org/api/v1/jobs
```

In Claude: Einstellungen, Connectoren, eigenen Connector hinzufügen, Adresse `https://mcp.example.org/mcp`. Der Aussteller muss von Anthropics ausgehenden Adressen erreichbar sein (keine Firewall oder WAF davor, die sie sperrt).

## Weitere Hinweise

- **Erreichbarkeit der API:** Der MCP-Server spricht die Stellwerk-API über `STELLWERK_API_URL` an. Im selben Compose-Netz ist das der Dienstname, sonst die Adresse des Rechners im Heimnetz. Die API liegt nie hinter dem Tunnel.
- **Ausfall:** Ist der Aussteller nicht erreichbar, antwortet `/mcp` mit 401. Es gibt keinen offenen Notzugang.
- **Überwachung:** `/health` eignet sich für Uptime Kuma (nur im Heimnetz abfragen).
