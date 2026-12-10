using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Dados;
using Webchat.Ia;
using Webchat.Plataforma;

namespace Webchat.Saude;

/// <summary>
/// <c>GET /api/v1/saude</c>: situação do banco, da plataforma (só a administração depende dela) e das IAs, sem dado
/// de conversa nem endereço de IA.
/// </summary>
public static class RotaDeSaude
{
    public sealed record Situacao(string Status, string Banco, string Plataforma, bool ChatAtivo, IReadOnlyList<SituacaoDaIa> Ias);

    public sealed record SituacaoDaIa(string Sistema, bool Configurada, bool Simulada);

    public static void MapRotaDeSaude(this IEndpointRouteBuilder app)
    {
        app.MapGet("/api/v1/saude", async (WebchatDbContext db, IServiceProvider servicos, IOptions<PlataformaOptions> opcoesDaPlataforma, IOptionsSnapshot<ChatOptions> chat, CatalogoDeIas ias, CancellationToken ct) =>
        {
            bool bancoOk;
            try
            {
                bancoOk = await db.Database.CanConnectAsync(ct);
            }
            catch (Exception)
            {
                bancoOk = false;
            }

            var plataforma = "sem_configuracao";
            if (opcoesDaPlataforma.Value.Configurada)
            {
                var bancoDaPlataforma = servicos.GetRequiredService<PlataformaDbContext>();
                try
                {
                    plataforma = await bancoDaPlataforma.Database.CanConnectAsync(ct) ? "ok" : "falha";
                }
                catch (Exception)
                {
                    plataforma = "falha";
                }
            }

            // A janela não depende da plataforma: sem ela, só a administração fica fora, e o status segue o banco.
            var situacao = new Situacao(
                bancoOk ? "ok" : "falha",
                bancoOk ? "ok" : "falha",
                plataforma,
                chat.Value.Ativo,
                ias.Todas().Select(i => new SituacaoDaIa(i.Sistema, ias.TemIa(i.Sistema), i.Ia.Simulada)).ToList());

            return bancoOk ? Results.Ok(situacao) : Results.Json(situacao, statusCode: StatusCodes.Status503ServiceUnavailable);
        });
    }
}
