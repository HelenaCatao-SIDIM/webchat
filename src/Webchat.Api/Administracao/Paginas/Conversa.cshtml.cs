using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Webchat.Plataforma;

namespace Webchat.Administracao.Paginas;

/// <summary>RN-AD-05: a conversa em balões e, em cada resposta do Sidinho, o caminho da IA. Só leitura (RN-AD-07).</summary>
public sealed class ConversaModel(ConsultaDeConversas consulta, NomesDaPlataforma nomes) : PageModel
{
    public DetalheDaConversa? Detalhe { get; private set; }
    public string? NaoEncontrada { get; private set; }
    public NomesDaPlataforma.Nomes Nomes { get; private set; } = new();

    public async Task<IActionResult> OnGetAsync(string protocolo)
    {
        var normalizado = ConsultaDeConversas.NormalizarProtocolo(protocolo);
        if (normalizado is not null && normalizado != protocolo) return Redirect("/conversas/" + normalizado);

        var detalhe = normalizado is null ? null : await consulta.DetalheAsync(normalizado, HttpContext.RequestAborted);
        if (detalhe is null)
        {
            NaoEncontrada = protocolo.Length > 30 ? protocolo[..30] : protocolo;
            Response.StatusCode = StatusCodes.Status404NotFound;
            return Page();
        }
        Detalhe = detalhe;

        {
            var c = detalhe.Conversa;
            Nomes = await nomes.BuscarAsync([new NomesDaPlataforma.Chave(c.Sistema, c.TenantId, c.ExternalUserId)], HttpContext.RequestAborted);
        }
        return Page();
    }
}
