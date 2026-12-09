using System.Collections.Concurrent;
using Webchat.Configuracao;
using Webchat.Ia;

namespace Webchat.Tests.Infra;

/// <summary>IA controlada pelo teste: registra o que recebeu e responde com a função dada.</summary>
public sealed class IaDeTeste(Func<PerguntaParaIa, int, Task<string>> responder) : IFabricaDeClientesDeIa, IClienteDeIa
{
    private int _chamadas;

    public ConcurrentQueue<PerguntaParaIa> Recebidas { get; } = new();

    public IClienteDeIa Criar(string sistema, IaOptions ia) => this;

    public Task<string> PerguntarAsync(PerguntaParaIa pergunta, CancellationToken ct)
    {
        Recebidas.Enqueue(pergunta);
        return responder(pergunta, Interlocked.Increment(ref _chamadas));
    }

    public static string Resposta(string texto, bool precisaDePessoa = false, string? motivo = null) =>
        System.Text.Json.JsonSerializer.Serialize(new
        {
            resposta = new
            {
                respostaFuncional = texto,
                classificacao = "ComportamentoEsperado",
                confianca = "alta",
                necessitaIntervencaoHumana = precisaDePessoa,
                motivoEncaminhamento = motivo,
            },
            passos = Array.Empty<object>(),
            metricas = new { duracaoMs = 1 },
            avisos = Array.Empty<string>(),
            revisao = "teste",
        });
}
