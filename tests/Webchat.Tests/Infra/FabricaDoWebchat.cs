using System.Collections.Concurrent;
using Microsoft.AspNetCore.Hosting;
using Microsoft.AspNetCore.Mvc.Testing;
using Microsoft.Extensions.Configuration;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Ia;
using Webchat.Passe;

namespace Webchat.Tests.Infra;

/// <summary>O webchat inteiro, em memória, sobre o banco de teste. Ambiente <c>Testing</c>: sem página de teste.</summary>
public sealed class FabricaDoWebchat(
    BancoDeTeste banco,
    Dictionary<string, string?>? ajustes = null,
    IFabricaDeClientesDeIa? ia = null,
    string ambiente = "Testing",
    PlataformaDeTeste? plataforma = null)
    : WebApplicationFactory<Program>
{
    public const string Segredo = "segredo-dos-testes-do-webchat-com-mais-de-32-bytes";

    public ConcurrentQueue<string> Log { get; } = new();

    /// <summary>Os textos configurados (<c>Chat:Textos</c>): os testes conferem qual texto aparece, não a redação.</summary>
    public TextosOptions Textos => Services.GetRequiredService<IOptions<ChatOptions>>().Value.Textos;

    protected override void ConfigureWebHost(IWebHostBuilder builder)
    {
        builder.UseEnvironment(ambiente);
        builder.ConfigureAppConfiguration((_, configuracao) =>
        {
            var valores = new Dictionary<string, string?>
            {
                ["ConnectionStrings:Webchat"] = banco.Conexao,
                // Em "Production" a plataforma é obrigatória: um endereço qualquer deixa os testes de produção
                // conferirem o que querem conferir.
                ["ConnectionStrings:Plataforma"] = plataforma?.Conexao
                    ?? (ambiente == "Production" ? "Host=localhost;Database=plataforma_dos_testes_de_producao;Timeout=2" : ""),
                ["Banco:MigrarAoIniciar"] = "true",
                ["Passe:Segredo"] = Segredo,
                ["Ias:serp:NomeDoSistema"] = "SERP",
                ["Ias:serp:Simulada"] = "true",
                ["Ias:serp:AtrasoSimuladoMs"] = "0",
                ["Ias:serp:TempoLimiteSegundos"] = "10",
                ["Chat:ConsultaACadaMs"] = "500",
                ["Logging:LogLevel:Default"] = "Debug",
                ["Logging:LogLevel:Microsoft.AspNetCore"] = "Debug",
                ["Logging:LogLevel:Microsoft.EntityFrameworkCore"] = "Debug",
            };
            // null tira o valor dos testes: vale o dos appsettings (por exemplo, o appsettings.Production.json).
            foreach (var (chave, valor) in ajustes ?? [])
                if (valor is null) valores.Remove(chave); else valores[chave] = valor;
            configuracao.AddInMemoryCollection(valores);
        });
        builder.ConfigureLogging(log => log.ClearProviders().AddProvider(new LogEmMemoria(Log)));
        builder.ConfigureServices(servicos =>
        {
            if (ia is not null) servicos.Replace(ServiceDescriptor.Singleton(ia));
        });
    }

    /// <summary>Um navegador da administração: guarda o cookie e não segue redirecionamentos.</summary>
    public ClienteDaAdministracao Administracao() =>
        new(CreateClient(new WebApplicationFactoryClientOptions { AllowAutoRedirect = false, HandleCookies = true }));

    public ClienteDaJanela Janela(string? tenant = null, string? pessoa = null, string sistema = "serp") =>
        new(CreateClient(), Services.GetRequiredService<GeradorDePasse>(),
            sistema, tenant ?? "cliente-" + Guid.NewGuid().ToString("N")[..8], pessoa ?? "pessoa-" + Guid.NewGuid().ToString("N")[..8]);

    private sealed class LogEmMemoria(ConcurrentQueue<string> destino) : ILoggerProvider
    {
        public ILogger CreateLogger(string categoria) => new Registrador(categoria, destino);
        public void Dispose() { }

        private sealed class Registrador(string categoria, ConcurrentQueue<string> destino) : ILogger
        {
            public IDisposable? BeginScope<TState>(TState state) where TState : notnull => null;
            public bool IsEnabled(LogLevel nivel) => true;

            public void Log<TState>(LogLevel nivel, EventId id, TState estado, Exception? erro, Func<TState, Exception?, string> formatar) =>
                destino.Enqueue($"{nivel} {categoria}: {formatar(estado, erro)} {erro}");
        }
    }
}
