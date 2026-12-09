using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Configuration.Json;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Conversas;
using Webchat.Dados;
using Webchat.HostDeTeste;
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
    .ValidateOnStart();
servicos.AddOptions<IasOptions>().BindConfiguration(IasOptions.Secao);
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
servicos.AddSingleton<IFabricaDeClientesDeIa, FabricaDeClientesDeIa>();
servicos.AddSingleton<CatalogoDeIas>();
servicos.AddSingleton<SinalDePerguntas>();
servicos.AddScoped<ServicoDeConversas>();
servicos.AddHostedService<RespondedorDePerguntas>();
servicos.AddHostedService<EncerradorDeInativas>();

var app = builder.Build();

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

app.Run();

/// <summary>Visível para os testes (WebApplicationFactory).</summary>
public partial class Program;
