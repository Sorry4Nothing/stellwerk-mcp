using ModelContextProtocol.AspNetCore;
using Stellwerk.Mcp;
using Stellwerk.Mcp.Tools;

var builder = WebApplication.CreateBuilder(args);

// Nur dieser Port, nicht der des Dashboards. Im Container auf allen Adressen.
builder.WebHost.UseUrls($"http://0.0.0.0:{Einstellungen.Port(builder.Configuration)}");

builder.Services.AddSingleton(sp => Einstellungen.Laden(sp.GetRequiredService<IConfiguration>()));
builder.Services.AddStellwerkApi();
builder.Services.AddSingleton(TimeProvider.System);

// Stateless: keine Sitzungen auf dem Server, jede Anfrage steht für sich.
builder.Services.AddMcpServer(o => o.ServerInstructions = Daten.ServerHinweis)
    .WithHttpTransport(o => o.SessionMode = HttpServerSessionMode.Stateless)
    .WithToolsFromAssembly();

var app = builder.Build();

// Fehlkonfiguration sofort beim Start melden, nicht erst bei der ersten Anfrage.
_ = app.Services.GetRequiredService<Einstellungen>();

app.MapGet("/health", () => Results.Json(new { status = "ok" }));
app.MapMcp("/mcp");

app.Run();

// Für die Tests (WebApplicationFactory).
public partial class Program;
