using System.Net.Http.Headers;
using Stellwerk.Mcp.Api;

namespace Stellwerk.Mcp;

public static class StellwerkApiRegistrierung
{
    public static IServiceCollection AddStellwerkApi(this IServiceCollection dienste)
    {
        dienste.AddHttpClient<IStellwerkApi, StellwerkApi>((sp, http) =>
            {
                var einstellungen = sp.GetRequiredService<Einstellungen>();
                // Basisadresse mit Schrägstrich am Ende, sonst fällt der letzte Pfadteil weg.
                var url = einstellungen.ApiUrl.AbsoluteUri;
                http.BaseAddress = new Uri(url.EndsWith('/') ? url : url + "/");
                http.DefaultRequestHeaders.Authorization = new AuthenticationHeaderValue("Bearer", einstellungen.ApiToken);
                http.Timeout = StellwerkApi.ZeitlimitDossier + TimeSpan.FromSeconds(10);
            })
            // Kein Folgen von Weiterleitungen: das Token geht nur an die eingestellte Adresse.
            .ConfigurePrimaryHttpMessageHandler(() => new HttpClientHandler { AllowAutoRedirect = false });
        return dienste;
    }
}
