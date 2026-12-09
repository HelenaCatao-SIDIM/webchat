using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.RegularExpressions;
using Webchat.Ia;

// SERPIA simulado (só desenvolvimento): o mesmo POST /api/chat do SERPIA, com a credencial do webchat
// (ADR-007, itens 2 e 5), respondido pela IA simulada do webchat. Aceita os mesmos comandos na pergunta
// ([lenta:N], [erro], [pessoa], [vazia], [invalida], [link]...) e imita dois desvios fixos do SERPIA:
// pedido de atendente e xingamento chegam com "precisa de pessoa", o motivo e o texto vazio.
var builder = WebApplication.CreateBuilder(args);
builder.WebHost.UseUrls(builder.Configuration["Urls"] ?? "http://localhost:5080");
var app = builder.Build();

var credencial = app.Configuration["Webchat:Credencial"];
if (string.IsNullOrWhiteSpace(credencial))
    throw new InvalidOperationException("Configure Webchat:Credencial (variável de ambiente Webchat__Credencial).");
var ia = new IaSimulada(TimeSpan.FromMilliseconds(Math.Max(0, app.Configuration.GetValue("AtrasoMs", 1500))), TimeProvider.System);

app.MapGet("/api/saude", () => Results.Ok(new { status = "ok", simulada = true }));

app.MapPost("/api/chat", async (HttpContext http, PedidoDoWebchat? pedido, CancellationToken ct) =>
{
    if (!CredencialConfere(http.Request.Headers.Authorization.ToString(), credencial))
        return Results.Problem(statusCode: StatusCodes.Status401Unauthorized, title: "Credencial do webchat ausente ou inválida.");
    if (string.IsNullOrWhiteSpace(pedido?.Pergunta))
        return Results.Problem(statusCode: StatusCodes.Status400BadRequest, title: "Pergunta vazia.");

    var pergunta = new PerguntaParaIa(
        pedido.Pergunta,
        pedido.Historico ?? [],
        new ContextoDaPergunta(pedido.Contexto?.Sistema ?? "serp", pedido.Contexto?.Tela, pedido.Contexto?.Erro));

    if (Desvios.Xingamento().IsMatch(pedido.Pergunta)) return Results.Content(Encaminhar("xingamento"), "application/json");
    if (Desvios.PedidoDeAtendente().IsMatch(pedido.Pergunta)) return Results.Content(Encaminhar("pedido_de_suporte"), "application/json");

    try
    {
        return Results.Content(await ia.PerguntarAsync(pergunta, ct), "application/json");
    }
    catch (HttpRequestException)
    {
        return Results.Problem(statusCode: StatusCodes.Status502BadGateway, title: "Falha simulada do modelo.");
    }
});

app.Run();

static bool CredencialConfere(string cabecalho, string esperada)
{
    const string prefixo = "Bearer ";
    if (!cabecalho.StartsWith(prefixo, StringComparison.OrdinalIgnoreCase)) return false;
    var recebida = Encoding.UTF8.GetBytes(cabecalho[prefixo.Length..].Trim());
    return CryptographicOperations.FixedTimeEquals(SHA256.HashData(recebida), SHA256.HashData(Encoding.UTF8.GetBytes(esperada)));
}

static string Encaminhar(string motivo) => JsonSerializer.Serialize(new
{
    resposta = new
    {
        respostaFuncional = "",
        classificacao = "OrientacaoExterna",
        confianca = "alta",
        resumoProblema = "Desvio fixo simulado.",
        regrasIdentificadas = Array.Empty<string>(),
        evidencias = Array.Empty<object>(),
        necessitaIntervencaoHumana = true,
        motivoEncaminhamento = motivo,
    },
    passos = Array.Empty<object>(),
    metricas = new { iteracoes = 0, ferramentasExecutadas = 0, tokensEntrada = 0, tokensSaida = 0, tokensTotais = 0, duracaoMs = 1, custoEstimadoUsd = 0m },
    avisos = Array.Empty<string>(),
    revisao = "simulada",
});

internal sealed record PedidoDoWebchat(string? Pergunta, List<MensagemDoHistorico>? Historico, ContextoDoWebchat? Contexto);

internal sealed record ContextoDoWebchat(string? Sistema, string? Tela, string? Erro);

internal static partial class Desvios
{
    [GeneratedRegex(@"\b(idiota|porcaria|merda|lixo)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    public static partial Regex Xingamento();

    [GeneratedRegex(@"\b(atendente|falar com (uma pessoa|algu[eé]m|o suporte)|humano)\b", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    public static partial Regex PedidoDeAtendente();
}
