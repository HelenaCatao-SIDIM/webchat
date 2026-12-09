using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;

namespace Webchat.Ia;

/// <summary>
/// Chama uma IA de verdade no contrato do ADR-007: <c>POST</c> no endereço configurado, com
/// <c>Authorization: Bearer &lt;credencial&gt;</c> e o corpo <c>{ pergunta, historico, contexto }</c>.
/// O tempo limite é do trabalhador (RN-IA-04); aqui não há nova tentativa.
/// </summary>
public sealed class ClienteHttpDeIa(HttpClient http, Uri endereco, string credencial) : IClienteDeIa
{
    /// <summary>Nome do cliente no <see cref="IHttpClientFactory"/>.</summary>
    public const string NomeDoCliente = "ia";

    /// <summary>Resposta maior que isso é recusada (o resultado do SERPIA, com passos e evidências, fica bem abaixo).</summary>
    public const int TamanhoMaximoDaResposta = 4 * 1024 * 1024;

    public static readonly TimeSpan TempoParaConectar = TimeSpan.FromSeconds(10);

    public async Task<string> PerguntarAsync(PerguntaParaIa pergunta, CancellationToken ct)
    {
        using var pedido = new HttpRequestMessage(HttpMethod.Post, endereco) { Content = JsonContent.Create(pergunta) };
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", credencial);
        pedido.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));

        HttpResponseMessage resposta;
        try
        {
            resposta = await http.SendAsync(pedido, ct);
        }
        catch (HttpRequestException e) when (e.HttpRequestError is HttpRequestError.ConnectionError
            or HttpRequestError.NameResolutionError or HttpRequestError.SecureConnectionError or HttpRequestError.ProxyTunnelError)
        {
            throw new FalhaDaIa(MotivosDeFalha.ForaDoAr, null, e);
        }
        catch (TaskCanceledException e) when (!ct.IsCancellationRequested && e.InnerException is TimeoutException)
        {
            // Não conectou dentro de TempoParaConectar.
            throw new FalhaDaIa(MotivosDeFalha.ForaDoAr, null, e);
        }

        using (resposta)
        {
            var status = (int)resposta.StatusCode;
            if (resposta.StatusCode is HttpStatusCode.Unauthorized or HttpStatusCode.Forbidden)
                throw new FalhaDaIa(MotivosDeFalha.CredencialRecusada, status);
            if (!resposta.IsSuccessStatusCode)
                throw new FalhaDaIa(MotivosDeFalha.Erro, status);

            return await resposta.Content.ReadAsStringAsync(ct);
        }
    }
}

/// <summary>Falha da IA com motivo conhecido. A mensagem nunca leva o texto da pergunta.</summary>
public sealed class FalhaDaIa(string motivo, int? statusHttp, Exception? causa = null)
    : Exception($"A IA falhou: {motivo}{(statusHttp is null ? "" : $" (HTTP {statusHttp})")}.", causa)
{
    public string Motivo { get; } = motivo;
    public int? StatusHttp { get; } = statusHttp;
}

/// <summary>Motivos do evento <c>ia_falhou</c> (Arquitetura, "Consistência, eventos e jobs").</summary>
public static class MotivosDeFalha
{
    public const string Erro = "erro";
    public const string ForaDoAr = "fora_do_ar";
    public const string CredencialRecusada = "credencial_recusada";
    public const string TempoLimite = "tempo_limite";
    public const string RespostaInvalida = "resposta_invalida";
    public const string SemIa = "sem_ia";
    public const string Reinicio = "reinicio";
    public const string SemResposta = "sem_resposta";
}
