using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Options;
using Webchat.Administracao;
using Webchat.Configuracao;
using Webchat.Conversas;
using Webchat.Dados;
using Webchat.HostDeTeste;
using Webchat.Implantacao;
using Webchat.Ia;
using Webchat.Passe;
using Webchat.Saude;
using Webchat.Seguranca;
using Webchat.Trabalho;

var builder = WebApplication.CreateBuilder(args);

// Segredos e ajustes da máquina, fora do Git (AGENTS.md). Fica logo depois dos appsettings, antes das
// variáveis de ambiente, que continuam valendo mais.
var fontes = builder.Configuration.Sources;
var depoisDosAppsettings = fontes.ToList().FindLastIndex(f => f is JsonConfigurationSource { Path: not null } j
    && j.Path.StartsWith("appsettings", StringComparison.OrdinalIgnoreCase)) + 1;
fontes.Insert(depoisDosAppsettings, new JsonConfigurationSource
{
    Path = "appsettings.Local.json",
    Optional = true,
    ReloadOnChange = true,
    FileProvider = builder.Environment.ContentRootFileProvider,
});

var servicos = builder.Services;
servicos.AddOptions<ChatOptions>().BindConfiguration(ChatOptions.Secao)
    .Validate(c => c.TamanhoMaximoMensagem > 0 && c.PerguntasPorHora > 0 && c.InatividadeMinutos > 0
        && c.MensagensDeHistorico >= 0 && c.SegundosParaAvisoDeDemora > 0 && c.ConsultaACadaMs >= 500,
        "Chat: limites precisam ser positivos.")
    .Validate(c => c.WhatsAppDoSuporte.Length == 0 || Encaminhamento.NumeroValido(c.WhatsAppDoSuporte),
        "Chat:WhatsAppDoSuporte precisa ser só dígitos, com o 55 e o DDD (ex.: 553197616899), ou vazio.")
    .ValidateOnStart();
servicos.AddOptions<IasOptions>().BindConfiguration(IasOptions.Secao).ValidateOnStart();
servicos.AddSingleton<IValidateOptions<IasOptions>, ValidacaoDasIas>();
servicos.AddOptions<TrabalhoOptions>().BindConfiguration(TrabalhoOptions.Secao);
servicos.AddOptions<JanelaOptions>().BindConfiguration(JanelaOptions.Secao);

servicos.AddDbContext<WebchatDbContext>((provedor, opcoes) =>
    opcoes.UseNpgsql(provedor.GetRequiredService<IConfiguration>().GetConnectionString("Webchat")
            ?? throw new InvalidOperationException("Configure ConnectionStrings:Webchat."))
        .UseSnakeCaseNamingConvention());

servicos.AddSingleton(TimeProvider.System);
servicos.AddProblemDetails();
servicos.AddPasseDoChat(builder.Configuration);
servicos.AddSingleton<GeradorDePasse>();
// Cliente da IA de verdade (ADR-007): o tempo limite é do trabalhador (RN-IA-04); sem redirecionamento, para a
// credencial não seguir para outro endereço; conexão que não abre em 10 segundos é "fora do ar".
servicos.AddHttpClient(ClienteHttpDeIa.NomeDoCliente, http =>
    {
        http.Timeout = Timeout.InfiniteTimeSpan;
        http.MaxResponseContentBufferSize = ClienteHttpDeIa.TamanhoMaximoDaResposta;
    })
    .ConfigurePrimaryHttpMessageHandler(() => new SocketsHttpHandler
    {
        AllowAutoRedirect = false,
        ConnectTimeout = ClienteHttpDeIa.TempoParaConectar,
        PooledConnectionLifetime = TimeSpan.FromMinutes(5),
    });
servicos.AddSingleton<IFabricaDeClientesDeIa, FabricaDeClientesDeIa>();
servicos.AddSingleton<CatalogoDeIas>();
servicos.AddSingleton<SinalDePerguntas>();
servicos.AddScoped<ServicoDeConversas>();
servicos.AddHostedService<RespondedorDePerguntas>();
servicos.AddHostedService<EncerradorDeInativas>();
servicos.AddAdministracao(builder.Environment);

var app = builder.Build();

// bin/deploy (ADR-010): confere, migra e grava o catálogo com a publicação nova, sem subir o serviço.
if (args.Contains(PreparacaoDaPublicacao.Argumento))
{
    var codigo = await PreparacaoDaPublicacao.RodarAsync(app.Services);
    // O log do console sai por outra thread: sem isto, o processo terminava antes de escrever o motivo da falha.
    await app.DisposeAsync();
    return codigo;
}

if (app.Configuration.GetValue<bool>("Banco:MigrarAoIniciar"))
{
    await using var escopo = app.Services.CreateAsyncScope();
    await escopo.ServiceProvider.GetRequiredService<WebchatDbContext>().Database.MigrateAsync();
}

app.UseCabecalhosDeSeguranca();
app.UseExceptionHandler();
app.UseStatusCodePages();

// A janela: /janela/ serve index.html. Sem cache longo, para que uma publicação valha na próxima abertura.
app.UseDefaultFiles();
app.UseStaticFiles(new StaticFileOptions
{
    OnPrepareResponse = arquivo => arquivo.Context.Response.Headers.CacheControl = "no-cache",
});

app.UseAuthentication();
app.UseAuthorization();

if (app.Environment.IsDevelopment()) app.MapHostDeTeste();

app.MapRotasDaConversa();
app.MapRotaDeSaude();
app.MapAdministracao();

app.Run();
return 0;

/// <summary>Visível para os testes (WebApplicationFactory).</summary>
public partial class Program;
