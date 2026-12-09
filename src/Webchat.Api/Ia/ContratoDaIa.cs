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

/// <summary>
/// O que o webchat usa da resposta da IA. O JSON inteiro fica guardado na mensagem.
/// <paramref name="TextoDescartado"/>: o texto citava contato fora do webchat e não é mostrado (RN-IA-05).
/// </summary>
public sealed partial record RespostaDaIa(
    string Texto,
    bool PrecisaDePessoa,
    string? MotivoEncaminhamento,
    string? Classificacao,
    string? Confianca,
    bool TextoDescartado = false)
{
    public const int TamanhoMaximoDoTexto = 20_000;

    /// <summary>Motivo quando o webchat descarta um texto que mandava a pessoa para fora do webchat.</summary>
    public const string MotivoContatoExterno = "contato_externo";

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
            var motivo = Curto(Campo(resposta, "motivoEncaminhamento"));

            // RN-IA-05, última barreira: a IA não manda a pessoa para WhatsApp nem telefone. Se mandar, o texto não
            // aparece e vale só o encaminhamento do webchat (RN-CV-08). O JSON guardado continua como veio.
            var descartado = CitaContatoExterno(texto);
            if (descartado)
            {
                texto = "";
                precisa = true;
                motivo ??= MotivoContatoExterno;
            }

            return new RespostaDaIa(
                texto.Trim(),
                precisa,
                motivo,
                Curto(Campo(resposta, "classificacao")),
                Curto(Campo(resposta, "confianca")),
                descartado);
        }
        catch (JsonException e)
        {
            throw new RespostaInvalida(e.GetType().Name);
        }
    }

    /// <summary>WhatsApp (o nome ou o link) ou telefone no formato com DDD entre parênteses ou com o 55 na frente.</summary>
    public static bool CitaContatoExterno(string texto) => ContatoExterno().IsMatch(texto);

    [System.Text.RegularExpressions.GeneratedRegex(
        @"whats\s*app|wa\.me/|\(\s*\d{2}\s*\)\s*9?\s*\d{4}[\s.-]?\d{4}|\+\s*55[\s\d().-]{10,}|\b55\d{10,11}\b",
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant)]
    private static partial System.Text.RegularExpressions.Regex ContatoExterno();

    private static string? Campo(JsonElement objeto, string nome) =>
        objeto.TryGetProperty(nome, out var valor) && valor.ValueKind == JsonValueKind.String ? valor.GetString() : null;

    private static string? Curto(string? valor) =>
        string.IsNullOrWhiteSpace(valor) ? null : valor.Trim() is var t && t.Length > 100 ? t[..100] : valor.Trim();
}

public sealed class RespostaInvalida(string motivo) : Exception($"Resposta da IA fora do contrato: {motivo}");
