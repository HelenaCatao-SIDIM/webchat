using System.Security.Claims;
using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authentication.Cookies;
using Microsoft.AspNetCore.DataProtection;
using Microsoft.AspNetCore.Mvc.Filters;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;
using Webchat.Dados;
using Webchat.Plataforma;

namespace Webchat.Administracao;

/// <summary>
/// A administração (capítulo 7 da Especificação, ADR-003): login com o e-mail e a senha da plataforma, cookie próprio
/// do webchat e a permissão conferida na plataforma a cada página. Páginas em Razor, em <c>Administracao/Paginas</c>.
/// </summary>
public static class ConfiguracaoDaAdministracao
{
    public const string Esquema = "AdministracaoDoWebchat";
    public const string Politica = "VerConversas";
    public const string CaminhoDoLogin = "/entrar";
    public const string ClaimCarimbo = "carimbo";

    private const string ChaveDoMotivo = "webchat.admin.motivo";

    public static IServiceCollection AddAdministracao(this IServiceCollection servicos, IHostEnvironment ambiente)
    {
        // A plataforma (ADR-003). Sem a conexão, a janela funciona e a administração fica fora; em produção, o
        // serviço não sobe sem ela.
        servicos.AddOptions<PlataformaOptions>().BindConfiguration(PlataformaOptions.Secao)
            .Configure<IConfiguration>((p, c) => p.Conexao = c.GetConnectionString("Plataforma") ?? "")
            .Validate<IHostEnvironment>((p, amb) => p.Configurada || !amb.IsProduction(),
                "Configure ConnectionStrings:Plataforma (o banco plataforma do SINC, com o usuário webchat).")
            .ValidateOnStart();
        servicos.AddOptions<AdministracaoOptions>().BindConfiguration(AdministracaoOptions.Secao)
            .Validate(a => a.HorasDeSessao > 0 && a.ConversasPorPagina is > 0 and <= 500
                && a.TentativasDeLogin > 0 && a.MinutosDeTentativas > 0, "Administracao: valores precisam ser positivos.")
            .ValidateOnStart();

        servicos.AddDbContext<PlataformaDbContext>((provedor, opcoes) =>
        {
            // Sem a conexão, o contexto existe mas não conecta: quem usa confere PlataformaOptions.Configurada antes.
            var conexao = provedor.GetRequiredService<IOptions<PlataformaOptions>>().Value.Conexao;
            (string.IsNullOrWhiteSpace(conexao) ? opcoes.UseNpgsql() : opcoes.UseNpgsql(conexao))
                .UseSnakeCaseNamingConvention()
                .UseQueryTrackingBehavior(QueryTrackingBehavior.NoTracking);
        });
        servicos.AddScoped<AcessoDaSidim>();
        servicos.AddScoped<NomesDaPlataforma>();
        servicos.AddHostedService<RegistroDoCatalogo>();

        servicos.AddSingleton<LimiteDeTentativas>();
        servicos.AddScoped<ConsultaDeConversas>();

        // Chaves do cookie no banco do webchat: valem depois de reiniciar e entram no backup.
        servicos.AddDataProtection().SetApplicationName("webchat").PersistKeysToDbContext<WebchatDbContext>();

        var cookieSeguro = ambiente.IsDevelopment() || ambiente.IsEnvironment("Testing")
            ? CookieSecurePolicy.SameAsRequest
            : CookieSecurePolicy.Always;
        servicos.AddAntiforgery(a =>
        {
            a.Cookie.Name = "webchat_admin_af";
            a.Cookie.SecurePolicy = cookieSeguro;
            a.Cookie.SameSite = SameSiteMode.Strict;
        });

        servicos.AddAuthentication().AddCookie(Esquema, cookie =>
        {
            cookie.Cookie.Name = "webchat_admin";
            cookie.Cookie.HttpOnly = true;
            cookie.Cookie.SecurePolicy = cookieSeguro;
            cookie.Cookie.SameSite = SameSiteMode.Lax;
            cookie.SlidingExpiration = true;
            cookie.LoginPath = CaminhoDoLogin;
            cookie.AccessDeniedPath = CaminhoDoLogin;
            cookie.ReturnUrlParameter = "voltar";
            cookie.Events = new CookieAuthenticationEvents
            {
                OnValidatePrincipal = ConferirNaPlataformaAsync,
                OnRedirectToLogin = contexto => RedirecionarParaOLogin(contexto),
                OnRedirectToAccessDenied = contexto => RedirecionarParaOLogin(contexto, "sem_acesso"),
            };
        });
        servicos.AddOptions<CookieAuthenticationOptions>(Esquema).Configure<IOptions<AdministracaoOptions>>((cookie, admin) =>
            cookie.ExpireTimeSpan = TimeSpan.FromHours(admin.Value.HorasDeSessao));

        servicos.AddAuthorizationBuilder().AddPolicy(Politica, politica => politica
            .AddAuthenticationSchemes(Esquema)
            .RequireAuthenticatedUser()
            .RequireAssertion(contexto => contexto.Resource is HttpContext http
                && Usuario(http)?.Pode(CatalogoDePermissoes.Conversas) == true));

        // Acentos como texto, não como entidades; <, >, &, aspas e apóstrofo continuam escapados.
        servicos.Configure<Microsoft.Extensions.WebEncoders.WebEncoderOptions>(o =>
            o.TextEncoderSettings = new System.Text.Encodings.Web.TextEncoderSettings(System.Text.Unicode.UnicodeRanges.All));

        servicos.AddRazorPages(paginas =>
        {
            paginas.RootDirectory = "/Administracao/Paginas";
            paginas.Conventions.AuthorizeFolder("/", Politica);
            paginas.Conventions.AllowAnonymousToPage("/Entrar");
        }).AddMvcOptions(mvc => mvc.Filters.Add(new CabecalhosDaAdministracao()));

        return servicos;
    }

    public static void MapAdministracao(this WebApplication app)
    {
        app.MapGet("/", () => Results.Redirect("/conversas")).ExcludeFromDescription();
        app.MapRazorPages();
    }

    /// <summary>O usuário conferido nesta requisição, ou nada.</summary>
    public static UsuarioDaSidim? Usuario(HttpContext http) => http.Items[typeof(UsuarioDaSidim)] as UsuarioDaSidim;

    public static ClaimsPrincipal Principal(UsuarioDaSidim usuario, string carimbo) =>
        new(new ClaimsIdentity(
        [
            new Claim(ClaimTypes.NameIdentifier, usuario.Id.ToString(System.Globalization.CultureInfo.InvariantCulture)),
            new Claim(ClaimCarimbo, carimbo),
        ], Esquema));

    /// <summary>
    /// RN-AD-02: a cada página, o usuário continua ativo, com a mesma senha e com a permissão. Revogar no SINC Admin
    /// vale na próxima página. Plataforma fora do ar: a página não abre, mas o cookie fica (sem sair à toa).
    /// </summary>
    private static async Task ConferirNaPlataformaAsync(CookieValidatePrincipalContext contexto)
    {
        var http = contexto.HttpContext;
        var acesso = http.RequestServices.GetRequiredService<IOptions<PlataformaOptions>>().Value.Configurada
            ? http.RequestServices.GetRequiredService<AcessoDaSidim>()
            : null;
        var principal = contexto.Principal;
        if (acesso is null || principal is null
            || !long.TryParse(principal.FindFirstValue(ClaimTypes.NameIdentifier), out var id))
        {
            await Rejeitar(contexto, acesso is null ? "indisponivel" : "sessao_encerrada", sair: acesso is not null);
            return;
        }

        ResultadoDoAcesso resultado;
        try
        {
            resultado = await acesso.ConferirAsync(id, principal.FindFirstValue(ClaimCarimbo), http.RequestAborted);
        }
        catch (Exception e) when (e is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            http.RequestServices.GetRequiredService<ILoggerFactory>().CreateLogger("Webchat.Administracao")
                .LogWarning("Plataforma fora do ar ao conferir o acesso: {Erro}.", e.GetType().Name);
            await Rejeitar(contexto, "indisponivel", sair: false);
            return;
        }

        switch (resultado.Situacao)
        {
            case SituacaoDoAcesso.Liberado:
                http.Items[typeof(UsuarioDaSidim)] = resultado.Usuario;
                break;
            case SituacaoDoAcesso.SemAcesso:
                await Rejeitar(contexto, "sem_acesso", sair: true);
                break;
            default:
                await Rejeitar(contexto, "sessao_encerrada", sair: true);
                break;
        }
    }

    private static async Task Rejeitar(CookieValidatePrincipalContext contexto, string motivo, bool sair)
    {
        contexto.RejectPrincipal();
        contexto.HttpContext.Items[ChaveDoMotivo] = motivo;
        if (sair) await contexto.HttpContext.SignOutAsync(Esquema);
    }

    private static Task RedirecionarParaOLogin(RedirectContext<CookieAuthenticationOptions> contexto, string? motivoPadrao = null)
    {
        var motivo = contexto.HttpContext.Items[ChaveDoMotivo] as string ?? motivoPadrao;
        // O ASP.NET monta o endereço inteiro com o esquema e o host da requisição. Atrás do nginx eles seriam os do
        // proxy (http, 127.0.0.1:3200): o navegador recebe só o caminho, que vale em qualquer endereço.
        var destino = Uri.TryCreate(contexto.RedirectUri, UriKind.Absolute, out var absoluto)
            ? absoluto.PathAndQuery
            : contexto.RedirectUri;
        if (motivo is not null) destino = QueryStringAdd(destino, "motivo", motivo);
        contexto.Response.Redirect(destino);
        return Task.CompletedTask;
    }

    private static string QueryStringAdd(string uri, string nome, string valor) =>
        uri + (uri.Contains('?') ? "&" : "?") + nome + "=" + Uri.EscapeDataString(valor);

    /// <summary>
    /// As páginas da administração: sem cache (têm conversas), sem quadro e sem script, com uma CSP fechada.
    /// </summary>
    private sealed class CabecalhosDaAdministracao : IResultFilter
    {
        public void OnResultExecuting(ResultExecutingContext contexto)
        {
            var cabecalhos = contexto.HttpContext.Response.Headers;
            cabecalhos.CacheControl = "no-store";
            cabecalhos.ContentSecurityPolicy =
                "default-src 'none'; style-src 'self'; img-src 'self'; form-action 'self'; base-uri 'none'; frame-ancestors 'none'";
        }

        public void OnResultExecuted(ResultExecutedContext contexto) { }
    }
}
