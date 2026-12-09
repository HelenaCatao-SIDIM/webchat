using System.Net;
using System.Net.Http.Headers;
using System.Net.Http.Json;
using System.Text.Json;
using Webchat.Conversas;
using Webchat.Passe;

namespace Webchat.Tests.Infra;

/// <summary>Faz o que a janela faz: chama a API com o passe de uma pessoa.</summary>
public sealed class ClienteDaJanela(HttpClient http, GeradorDePasse gerador, string sistema, string tenant, string pessoa)
{
    public static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web);

    public string Sistema { get; } = sistema;
    public string Tenant { get; } = tenant;
    public string Pessoa { get; } = pessoa;
    public HttpClient Http { get; } = http;

    public string Passe(TimeSpan? validade = null) => gerador.Gerar(Sistema, Tenant, Pessoa, validade);

    public async Task<HttpResponseMessage> EnviarAsync(HttpMethod metodo, string caminho, object? corpo = null, string? passe = null)
    {
        using var pedido = new HttpRequestMessage(metodo, caminho);
        pedido.Headers.Authorization = new AuthenticationHeaderValue("Bearer", passe ?? Passe());
        if (corpo is not null) pedido.Content = JsonContent.Create(corpo, options: Json);
        return await Http.SendAsync(pedido);
    }

    public async Task<EstadoDaJanela> EstadoAsync() =>
        await Ler(await EnviarAsync(HttpMethod.Get, "/api/v1/conversa"), HttpStatusCode.OK);

    public Task<HttpResponseMessage> PerguntarAsync(string texto, Guid? chave = null) =>
        EnviarAsync(HttpMethod.Post, "/api/v1/conversa/mensagens", new { texto, chaveDeEnvio = chave ?? Guid.NewGuid() });

    public async Task<EstadoDaJanela> PerguntarEEsperarAsync(string texto) =>
        await EsperarRespostaAsync(await Ler(await PerguntarAsync(texto), HttpStatusCode.Accepted));

    public Task<HttpResponseMessage> AvaliarAsync(long mensagem, string valor) =>
        EnviarAsync(HttpMethod.Post, $"/api/v1/conversa/mensagens/{mensagem}/avaliacao", new { avaliacao = valor });

    public Task<HttpResponseMessage> TentarDeNovoAsync(long mensagem) =>
        EnviarAsync(HttpMethod.Post, $"/api/v1/conversa/mensagens/{mensagem}/tentar-de-novo", new { });

    public Task<HttpResponseMessage> NovaAsync() =>
        EnviarAsync(HttpMethod.Post, "/api/v1/conversa/nova", new { });

    /// <summary>Consulta como a janela até não haver pergunta pendente.</summary>
    public async Task<EstadoDaJanela> EsperarRespostaAsync(EstadoDaJanela? estado = null, int segundos = 20)
    {
        var limite = DateTime.UtcNow.AddSeconds(segundos);
        estado ??= await EstadoAsync();
        while (estado.Conversa?.AguardandoResposta == true)
        {
            if (DateTime.UtcNow > limite) throw new TimeoutException("A pergunta continuou pendente.");
            await Task.Delay(100);
            estado = await EstadoAsync();
        }
        return estado;
    }

    public static async Task<EstadoDaJanela> Ler(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == esperado, $"Esperava {esperado}, veio {resposta.StatusCode}: {corpo}");
        return JsonSerializer.Deserialize<EstadoDaJanela>(corpo, Json)!;
    }

    public static async Task<Problema> Problema(HttpResponseMessage resposta, HttpStatusCode esperado)
    {
        var corpo = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == esperado, $"Esperava {esperado}, veio {resposta.StatusCode}: {corpo}");
        Assert.StartsWith("application/problem+json", resposta.Content.Headers.ContentType?.ToString());
        return JsonSerializer.Deserialize<Problema>(corpo, Json)!;
    }
}

public sealed record Problema(int Status, string Title, string Detail, string Codigo);
