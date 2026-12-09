using Webchat.Passe;

namespace Webchat.Conversas;

/// <summary>API da janela (Arquitetura, "Arquivos e API"). Toda rota exige o passe e devolve o estado da janela.</summary>
public static class RotasDaConversa
{
    public static void MapRotasDaConversa(this IEndpointRouteBuilder app)
    {
        var conversa = app.MapGroup("/api/v1/conversa").ExigirPasse();

        conversa.MapGet("", (HttpContext http, ServicoDeConversas servico, CancellationToken ct) =>
            servico.EstadoAsync(http.PessoaDoPasse(), ct));

        conversa.MapPost("/mensagens", async (HttpContext http, PerguntaEnviada pedido, ServicoDeConversas servico, CancellationToken ct) =>
            TypedResults.Accepted("/api/v1/conversa", await servico.PerguntarAsync(http.PessoaDoPasse(), pedido, ct)));

        conversa.MapPost("/mensagens/{id:long}/avaliacao", (HttpContext http, long id, AvaliacaoEnviada pedido, ServicoDeConversas servico, CancellationToken ct) =>
            servico.AvaliarAsync(http.PessoaDoPasse(), id, pedido, ct));

        conversa.MapPost("/mensagens/{id:long}/tentar-de-novo", async (HttpContext http, long id, ServicoDeConversas servico, CancellationToken ct) =>
            TypedResults.Accepted("/api/v1/conversa", await servico.TentarDeNovoAsync(http.PessoaDoPasse(), id, ct)));

        conversa.MapPost("/nova", (HttpContext http, ServicoDeConversas servico, CancellationToken ct) =>
            servico.NovaConversaAsync(http.PessoaDoPasse(), ct));
    }
}
