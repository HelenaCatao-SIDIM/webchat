using System.Collections.Concurrent;
using System.Net;
using System.Net.Sockets;
using Microsoft.AspNetCore.Builder;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Http;
using Microsoft.Extensions.Logging;

namespace Webchat.Tests.Infra;

/// <summary>
/// Um SERPIA de mentira, num servidor HTTP de verdade (porta livre da máquina): registra o que o webchat mandou e
/// responde com a função do teste. Serve para testar o cliente HTTP da IA (ADR-007) sem o SERPIA.
/// </summary>
public sealed class SerpiaFalsa : IAsyncDisposable
{
    public const string Credencial = "credencial-dos-testes-do-serpia-com-mais-de-32";

    private readonly WebApplication _app;

    private SerpiaFalsa(WebApplication app) => _app = app;

    public ConcurrentQueue<PedidoRecebido> Recebidos { get; } = new();

    public string Endereco { get; private set; } = "";

    public static async Task<SerpiaFalsa> IniciarAsync(Func<PedidoRecebido, (int Status, string Corpo)> responder, int porta = 0)
    {
        var builder = WebApplication.CreateSlimBuilder();
        builder.WebHost.UseUrls($"http://127.0.0.1:{porta}");
        builder.Logging.ClearProviders();
        var app = builder.Build();
        var falsa = new SerpiaFalsa(app);

        app.MapPost("/api/chat", async (HttpContext http) =>
        {
            using var leitor = new StreamReader(http.Request.Body);
            var pedido = new PedidoRecebido(
                http.Request.Path,
                http.Request.Headers.Authorization.ToString(),
                http.Request.ContentType ?? "",
                await leitor.ReadToEndAsync());
            falsa.Recebidos.Enqueue(pedido);
            var (status, corpo) = responder(pedido);
            return Results.Content(corpo, "application/json", statusCode: status);
        });

        await app.StartAsync();
        falsa.Endereco = app.Urls.Single().TrimEnd('/') + "/api/chat";
        return falsa;
    }

    /// <summary>Uma porta livre da máquina, onde nada escuta: o SERPIA desligado.</summary>
    public static int PortaLivre()
    {
        var ouvinte = new TcpListener(IPAddress.Loopback, 0);
        ouvinte.Start();
        var porta = ((IPEndPoint)ouvinte.LocalEndpoint).Port;
        ouvinte.Stop();
        return porta;
    }

    /// <summary>Configuração do webchat apontando para uma IA de verdade nesse endereço.</summary>
    public static Dictionary<string, string?> Ajustes(string endereco, string? credencial = Credencial) => new()
    {
        ["Ias:serp:Simulada"] = "false",
        ["Ias:serp:Endereco"] = endereco,
        ["Ias:serp:Credencial"] = credencial,
    };

    public async ValueTask DisposeAsync()
    {
        await _app.StopAsync();
        await _app.DisposeAsync();
    }
}

public sealed record PedidoRecebido(string Caminho, string Autorizacao, string TipoDoConteudo, string Corpo);
