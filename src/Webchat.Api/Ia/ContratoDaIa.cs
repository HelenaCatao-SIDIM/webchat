using System.Text.Json;
using System.Text.Json.Serialization;

namespace Webchat.Ia;

// Contrato único com as IAs (ADR-007). O que vai: a pergunta, o histórico e o contexto (RN-IA-02).
// Nunca o passe, o nome, o identificador da pessoa nem o cliente.

public sealed record MensagemDoHistorico(
    [property: JsonPropertyName("papel")] string Papel,
    [property: JsonPropertyName("conteudo")] string Conteudo)
{
    public const string Pessoa = "user";
    public const string Ia = "assistant";
}

public sealed record ContextoDaPergunta(
    [property: JsonPropertyName("sistema")] string Sistema,
    [property: JsonPropertyName("tela"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Tela = null,
    [property: JsonPropertyName("erro"), JsonIgnore(Condition = JsonIgnoreCondition.WhenWritingNull)] string? Erro = null);

public sealed record PerguntaParaIa(
    [property: JsonPropertyName("pergunta")] string Pergunta,
    [property: JsonPropertyName("historico")] IReadOnlyList<MensagemDoHistorico> Historico,
    [property: JsonPropertyName("contexto")] ContextoDaPergunta Contexto);

public interface IClienteDeIa
{
    /// <summary>Devolve o JSON da IA como veio. Falha (fora do ar, erro, tempo limite) vira exceção.</summary>
    Task<string> PerguntarAsync(PerguntaParaIa pergunta, CancellationToken ct);
}

/// <summary>O que o webchat usa da resposta da IA. O JSON inteiro fica guardado na mensagem.</summary>
public sealed record RespostaDaIa(
    string Texto,
    bool PrecisaDePessoa,
    string? MotivoEncaminhamento,
    string? Classificacao,
    string? Confianca)
{
    public const int TamanhoMaximoDoTexto = 20_000;

    /// <summary>Lê o formato do SERPIA (<c>ResultadoInvestigacao</c>). JSON fora do formato vira <see cref="RespostaInvalida"/>.</summary>
    public static RespostaDaIa Ler(string json)
    {
        try
        {
            using var documento = JsonDocument.Parse(json);
            if (documento.RootElement.ValueKind != JsonValueKind.Object
                || !documento.RootElement.TryGetProperty("resposta", out var resposta)
                || resposta.ValueKind != JsonValueKind.Object)
            {
                throw new RespostaInvalida("sem o objeto resposta");
            }

            var texto = Campo(resposta, "respostaFuncional") ?? "";
            if (texto.Length > TamanhoMaximoDoTexto) texto = texto[..TamanhoMaximoDoTexto];

            var precisa = resposta.TryGetProperty("necessitaIntervencaoHumana", out var marca)
                && marca.ValueKind == JsonValueKind.True;

            return new RespostaDaIa(
                texto.Trim(),
                precisa,
                Curto(Campo(resposta, "motivoEncaminhamento")),
                Curto(Campo(resposta, "classificacao")),
                Curto(Campo(resposta, "confianca")));
        }
        catch (JsonException e)
        {
            throw new RespostaInvalida(e.GetType().Name);
        }
    }

    private static string? Campo(JsonElement objeto, string nome) =>
        objeto.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static string? Curto(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim() is var t && t.Length > 100 ? t[..100] : valor.Trim();
}

public sealed class RespostaInvalida(string motivo) : Exception($"Resposta da IA fora do contrato: {motivo}");
