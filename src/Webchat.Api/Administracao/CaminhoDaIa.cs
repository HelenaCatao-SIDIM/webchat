using System.Text.Json;

namespace Webchat.Administracao;

/// <summary>
/// O caminho da IA numa resposta (RN-AD-05), lido do resultado que a IA devolveu e que o webchat guardou inteiro
/// (formato do SERPIA, ADR-007). Campo que falta ou vem em outro formato fica vazio; nada aqui quebra a página.
/// </summary>
public sealed record CaminhoDaIa(
    string? Classificacao,
    string? Confianca,
    bool PrecisaDePessoa,
    string? MotivoDaIa,
    IReadOnlyList<PassoDaIa> Passos,
    IReadOnlyList<EvidenciaDaIa> Evidencias,
    int? TempoMs,
    long? TokensDeEntrada,
    long? TokensDeSaida,
    long? TokensTotais,
    decimal? CustoEstimadoUsd,
    string? Revisao)
{
    private const int MaximoDeItens = 200;
    private const int MaximoDoTexto = 2000;

    public static CaminhoDaIa? Ler(string json, int? duracaoMedidaMs)
    {
        try
        {
            using var documento = JsonDocument.Parse(json);
            var raiz = documento.RootElement;
            if (raiz.ValueKind != JsonValueKind.Object) return null;
            var resposta = Objeto(raiz, "resposta");
            var metricas = Objeto(raiz, "metricas");

            var passos = Lista(raiz, "passos").Select(p => new PassoDaIa(
                Texto(p, "ferramenta"), Texto(p, "resumo"), Int(Inteiro(p, "duracaoMs")), Booleano(p, "erro"))).ToList();
            var evidencias = Lista(resposta, "evidencias").Select(e => new EvidenciaDaIa(
                Texto(e, "arquivo"), Texto(e, "linhas"), Texto(e, "metodo"), Texto(e, "explicacao"))).ToList();

            return new CaminhoDaIa(
                Texto(resposta, "classificacao"),
                Texto(resposta, "confianca"),
                Booleano(resposta, "necessitaIntervencaoHumana"),
                Texto(resposta, "motivoEncaminhamento"),
                passos,
                evidencias,
                duracaoMedidaMs ?? Int(Inteiro(metricas, "duracaoMs")),
                Inteiro(metricas, "tokensEntrada"),
                Inteiro(metricas, "tokensSaida"),
                Inteiro(metricas, "tokensTotais"),
                Decimal(metricas, "custoEstimadoUsd"),
                Texto(resposta, "revisaoAnalisada") ?? Texto(raiz, "revisao"));
        }
        catch (JsonException)
        {
            return null;
        }
    }

    private static JsonElement Objeto(JsonElement pai, string nome) =>
        pai.ValueKind == JsonValueKind.Object && pai.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Object ? v : default;

    private static IEnumerable<JsonElement> Lista(JsonElement pai, string nome) =>
        pai.ValueKind == JsonValueKind.Object && pai.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Array
            ? v.EnumerateArray().Where(i => i.ValueKind == JsonValueKind.Object).Take(MaximoDeItens).ToList()
            : [];

    private static string? Texto(JsonElement pai, string nome)
    {
        if (pai.ValueKind != JsonValueKind.Object || !pai.TryGetProperty(nome, out var v)) return null;
        var texto = v.ValueKind switch
        {
            JsonValueKind.String => v.GetString(),
            JsonValueKind.Number => v.GetRawText(),
            _ => null,
        };
        if (string.IsNullOrWhiteSpace(texto)) return null;
        texto = texto.Trim();
        return texto.Length > MaximoDoTexto ? texto[..MaximoDoTexto] + "…" : texto;
    }

    private static long? Inteiro(JsonElement pai, string nome) =>
        pai.ValueKind == JsonValueKind.Object && pai.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetInt64(out var n) && n >= 0 ? n : null;

    private static int? Int(long? valor) => valor is long n && n <= int.MaxValue ? (int)n : null;

    private static decimal? Decimal(JsonElement pai, string nome) =>
        pai.ValueKind == JsonValueKind.Object && pai.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number
            && v.TryGetDecimal(out var d) && d >= 0 ? d : null;

    private static bool Booleano(JsonElement pai, string nome) =>
        pai.ValueKind == JsonValueKind.Object && pai.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.True;
}

public sealed record PassoDaIa(string? Ferramenta, string? Resumo, int? DuracaoMs, bool Erro);

public sealed record EvidenciaDaIa(string? Arquivo, string? Linhas, string? Metodo, string? Explicacao);
