using System.Globalization;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Webchat.Ia;

/// <summary>
/// IA de mentira que fala o contrato do SERPIA, para desenvolvimento e testes. Comandos na pergunta:
/// <c>[erro]</c> falha; <c>[falha-uma-vez]</c> falha na primeira vez e responde no "Tentar de novo";
/// <c>[lenta:N]</c> demora N segundos; <c>[pessoa]</c> orienta e marca "precisa de pessoa" (motivo
/// <c>certificado_digital</c>); <c>[pessoa-sem-texto]</c> só marca (<c>pedido_de_suporte</c>); <c>[motivo:X]</c> só
/// marca, com o motivo X; <c>[vazia]</c> devolve texto vazio sem marca; <c>[invalida]</c> devolve JSON fora do contrato;
/// <c>[link]</c> responde com links.
/// </summary>
public sealed partial class IaSimulada(TimeSpan atraso, TimeProvider relogio) : IClienteDeIa
{
    private static readonly System.Collections.Concurrent.ConcurrentDictionary<string, bool> JaFalharam = new();

    public async Task<string> PerguntarAsync(PerguntaParaIa pergunta, CancellationToken ct)
    {
        var texto = pergunta.Pergunta;
        var lenta = Lenta().Match(texto);
        var espera = lenta.Success
            ? TimeSpan.FromSeconds(double.Parse(lenta.Groups[1].Value, CultureInfo.InvariantCulture))
            : atraso;
        if (espera > TimeSpan.Zero) await Task.Delay(espera, relogio, ct);

        if (texto.Contains("[erro]", StringComparison.OrdinalIgnoreCase))
            throw new HttpRequestException("IA simulada fora do ar.");
        if (texto.Contains("[falha-uma-vez]", StringComparison.OrdinalIgnoreCase) && JaFalharam.TryAdd(texto, true))
        {
            if (JaFalharam.Count > 1000) JaFalharam.Clear();
            throw new HttpRequestException("IA simulada fora do ar uma vez.");
        }
        if (texto.Contains("[invalida]", StringComparison.OrdinalIgnoreCase))
            return """{"outra":"coisa"}""";

        var motivo = Motivo().Match(texto);
        if (motivo.Success)
            return Resultado("", "InformacaoInsuficiente", "baixa", true, motivo.Groups[1].Value.ToLowerInvariant());
        if (texto.Contains("[pessoa-sem-texto]", StringComparison.OrdinalIgnoreCase))
            return Resultado("", "InformacaoInsuficiente", "baixa", true, "pedido_de_suporte");
        if (texto.Contains("[pessoa]", StringComparison.OrdinalIgnoreCase))
            return Resultado(
                "Para anexar o certificado, abra Configurações > Certificado digital e clique em Importar.\n" +
                "Se o arquivo não aparecer, confira se ele está no formato .pfx.",
                "ErroDeUtilizacao", "media", true, "certificado_digital");
        if (texto.Contains("[vazia]", StringComparison.OrdinalIgnoreCase))
            return Resultado("", "InformacaoInsuficiente", "baixa", false, null);
        if (texto.Contains("[link]", StringComparison.OrdinalIgnoreCase))
            return Resultado(
                "Veja o passo a passo em https://ajuda.sidim.com.br/serp/notas e a lista em http://exemplo.invalid/lista.\n" +
                "Este outro não vira link: javascript:alert(1)",
                "ComportamentoEsperado", "alta", false, null);

        var historico = pergunta.Historico.Count(m => m.Papel == MensagemDoHistorico.Pessoa);
        return Resultado(
            $"Esta é uma resposta simulada do Sidinho sobre o {pergunta.Contexto.Sistema.ToUpperInvariant()}.\n" +
            $"Recebi sua pergunta com {texto.Length} caracteres e {historico} perguntas anteriores no histórico.",
            "ComportamentoEsperado", "alta", false, null);
    }

    private static string Resultado(string texto, string classificacao, string confianca, bool precisaDePessoa, string? motivo) =>
        JsonSerializer.Serialize(new
        {
            resposta = new
            {
                respostaFuncional = texto,
                classificacao,
                confianca,
                resumoProblema = "Pergunta simulada.",
                regrasIdentificadas = Array.Empty<string>(),
                evidencias = new[]
                {
                    new { arquivo = "simulado/Exemplo.cs", linhas = "10-20", metodo = "Exemplo", trecho = (string?)null, explicacao = "Evidência simulada.", tipo = "RegraNegocio" },
                },
                necessitaIntervencaoHumana = precisaDePessoa,
                motivoEncaminhamento = motivo,
                revisaoAnalisada = "simulada",
            },
            passos = new[]
            {
                new { iteracao = 1, ferramenta = "simulada", argumentos = "", resumo = "Passo simulado.", duracaoMs = 5, caracteresResultado = 0, erro = false },
            },
            metricas = new { iteracoes = 1, ferramentasExecutadas = 1, tokensEntrada = 100, tokensSaida = 50, tokensTotais = 150, duracaoMs = 5, custoEstimadoUsd = 0.0001m },
            avisos = Array.Empty<string>(),
            revisao = "simulada",
        });

    [GeneratedRegex(@"\[lenta:(\d{1,3})\]", RegexOptions.IgnoreCase)]
    private static partial Regex Lenta();

    [GeneratedRegex(@"\[motivo:([a-z_]{1,40})\]", RegexOptions.IgnoreCase)]
    private static partial Regex Motivo();
}
