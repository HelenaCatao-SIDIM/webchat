using System.Globalization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Webchat.Dominio;
using Webchat.Plataforma;

namespace Webchat.Administracao.Paginas;

/// <summary>
/// RN-AD-03 e RN-AD-04: a lista de conversas, da mais recente para a mais antiga, com filtros, busca pelo protocolo
/// e os indicadores do período filtrado. Só leitura (RN-AD-07).
/// </summary>
public sealed class ConversasModel(ConsultaDeConversas consulta, NomesDaPlataforma nomes) : PageModel
{
    public const int DiasPadrao = 30;

    public FiltroDeConversas Filtro { get; private set; } = new();
    public PaginaDaLista Lista { get; private set; } = null!;
    public NomesDaPlataforma.Nomes Nomes { get; private set; } = new();
    public IReadOnlyList<string> Sistemas { get; private set; } = [];
    public IReadOnlyList<ClienteComConversas> Clientes { get; private set; } = [];
    public string? Protocolo { get; private set; }
    public string? ProtocoloNaoEncontrado { get; private set; }

    public async Task<IActionResult> OnGetAsync(
        string? protocolo, string? de, string? ate, string? sistema, string? cliente, string? origem,
        string? precisou, string? nao_ajudou, int pagina = 1)
    {
        var ct = HttpContext.RequestAborted;

        // Busca pelo protocolo do resumo enviado ao suporte (RN-AD-03, ADR-011): achou, abre a conversa.
        if (!string.IsNullOrWhiteSpace(protocolo))
        {
            Protocolo = protocolo.Trim();
            if (Protocolo.Length > 30) Protocolo = Protocolo[..30];
            var normalizado = ConsultaDeConversas.NormalizarProtocolo(Protocolo);
            if (normalizado is not null && await consulta.ProtocoloExisteAsync(normalizado, ct) is { } achado)
                return Redirect("/conversas/" + Uri.EscapeDataString(achado));
            ProtocoloNaoEncontrado = normalizado ?? Protocolo;
        }

        // Sem período na URL, os últimos 30 dias; com o campo vazio, todo o período.
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, ConsultaDeConversas.Brasilia).DateTime);
        var semPeriodo = !Request.Query.ContainsKey("de") && !Request.Query.ContainsKey("ate");
        var (sistemaDoCliente, tenant) = Cliente(cliente);
        Filtro = new FiltroDeConversas(
            semPeriodo ? hoje.AddDays(1 - DiasPadrao) : Data(de),
            semPeriodo ? hoje : Data(ate),
            Valor(sistema) ?? sistemaDoCliente,
            tenant,
            origem is Origens.Bolinha or Origens.ErroNaTela ? origem : null,
            precisou == "1",
            nao_ajudou == "1",
            Math.Clamp(pagina, 1, 100_000));

        Sistemas = await consulta.SistemasAsync(ct);
        Clientes = await consulta.ClientesAsync(ct);
        Lista = ProtocoloNaoEncontrado is null
            ? await consulta.ListarAsync(Filtro, ct)
            : new PaginaDaLista([], false, new Indicadores(0, 0, 0, 0, 0, null, 0));

        {
            Nomes = await nomes.BuscarAsync(
                Lista.Linhas.Select(l => new NomesDaPlataforma.Chave(l.Sistema, l.TenantId, l.ExternalUserId))
                    .Concat(Clientes.Select(c => new NomesDaPlataforma.Chave(c.Sistema, c.TenantId, ""))),
                ct);
        }

        return Page();
    }

    public string NomeDoSistema(string codigo) => Nomes.Sistema(codigo) ?? codigo;

    public string ValorDoCliente(ClienteComConversas c) => c.Sistema + ":" + c.TenantId;

    public string? ClienteEscolhido => Filtro.TenantId is null || Filtro.Sistema is null ? null : Filtro.Sistema + ":" + Filtro.TenantId;

    /// <summary>A mesma busca, em outra página.</summary>
    public string Pagina(int pagina)
    {
        var parametros = Request.Query
            .Where(q => q.Key != "pagina" && q.Key != "protocolo")
            .ToDictionary(q => q.Key, q => (string?)q.Value.ToString());
        if (!parametros.ContainsKey("de") && !parametros.ContainsKey("ate"))
        {
            parametros["de"] = Filtro.De?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
            parametros["ate"] = Filtro.Ate?.ToString("yyyy-MM-dd", CultureInfo.InvariantCulture) ?? "";
        }
        parametros["pagina"] = pagina.ToString(CultureInfo.InvariantCulture);
        return Microsoft.AspNetCore.WebUtilities.QueryHelpers.AddQueryString("/conversas", parametros);
    }

    private static DateOnly? Data(string? valor) =>
        DateOnly.TryParseExact(valor, "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var data) ? data : null;

    private static string? Valor(string? valor) =>
        string.IsNullOrWhiteSpace(valor) || valor.Length > 100 ? null : valor.Trim();

    private static (string? Sistema, string? Tenant) Cliente(string? valor)
    {
        if (Valor(valor) is not { } v) return (null, null);
        var separador = v.IndexOf(':');
        return separador <= 0 || separador == v.Length - 1 ? (null, null) : (v[..separador], v[(separador + 1)..]);
    }
}
