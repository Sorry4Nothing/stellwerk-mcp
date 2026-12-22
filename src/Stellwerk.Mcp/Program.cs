using ModelContextProtocol.AspNetCore;
using Stellwerk.Mcp;
using Stellwerk.Mcp.Tools;

var builder = WebApplication.CreateBuilder(args);

// Nur dieser Port, nicht der des Dashboards. Im Container auf allen Adressen.
builder.WebHost.UseUrls($"http://0.0.0.0:{Einstellungen.Port(builder.Configuration)}");

builder.Services.AddSingleton(sp => Einstellungen.Laden(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddSingleton(TimeProvider.System);
builder.Services.AddStellwerkApi();
builder.Services.AddAnmeldung();

// Stateless: keine Sitzungen auf dem Server, jede Anfrage steht für sich.
builder.Services.AddMcpServer(o => o.ServerInstructions = Daten.ServerHinweis)
    .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();

// Fehlkonfiguration sofort beim Start melden, nicht erst bei der ersten Anfrage.
_ = app.Services.GetRequiredService<Einstellungen>();

app.UseAuthentication();
app.UseAuthorization();

app.MapGet("/health", () => Results.Json(new { status = "ok" }));
app.MapMetadaten();
// Ohne gültiges Token des erlaubten Kontos kommt man nicht bis zu den Werkzeugen.
app.MapMcp("/mcp").RequireAuthorization(Anmelden.Richtlinie);

app.Run();

// Für die Tests (WebApplicationFactory).
public partial class Program;
