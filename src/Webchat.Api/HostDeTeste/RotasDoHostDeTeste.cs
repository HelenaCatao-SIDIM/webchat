using Microsoft.Extensions.FileProviders;
using Webchat.Passe;

namespace Webchat.HostDeTeste;

/// <summary>
/// Página que faz o papel do ERP com o <c>sinc.js</c> (bolinha, X e quadro), só em desenvolvimento.
/// <c>POST /dev/passe</c> emite passes como o SINC emitirá no M3.
/// </summary>
public static class RotasDoHostDeTeste
{
    public sealed record PedidoDePasse(string? Sistema, string? TenantId, string? ExternalUserId, int? ValidadeSegundos, bool? Adulterado);

    public static void MapHostDeTeste(this WebApplication app)
    {
        // A pasta não é publicada: fora do projeto (publicação rodando em desenvolvimento) não há página.
        var pasta = Path.Combine(app.Environment.ContentRootPath, "HostDeTeste");
        if (Directory.Exists(pasta))
        {
            app.UseStaticFiles(new StaticFileOptions
            {
                FileProvider = new PhysicalFileProvider(pasta),
                RequestPath = "/dev",
                OnPrepareResponse = arquivo => arquivo.Context.Response.Headers.CacheControl = "no-cache",
            });
        }

        app.MapGet("/dev/host", () => Results.Redirect("/dev/host.html"));

        app.MapPost("/dev/passe", (PedidoDePasse pedido, GeradorDePasse gerador) =>
        {
            var validade = TimeSpan.FromSeconds(pedido.ValidadeSegundos ?? (int)PasseDoChat.Validade.TotalSeconds);
            var segredo = pedido.Adulterado == true ? "outro-segredo-que-o-webchat-nao-conhece-0123456789" : null;
            var passe = gerador.Gerar(
                string.IsNullOrWhiteSpace(pedido.Sistema) ? "serp" : pedido.Sistema,
                string.IsNullOrWhiteSpace(pedido.TenantId) ? "cliente-teste" : pedido.TenantId,
                string.IsNullOrWhiteSpace(pedido.ExternalUserId) ? "pessoa-a" : pedido.ExternalUserId,
                validade,
                segredo);
            return Results.Ok(new { passe });
        });
    }
}
