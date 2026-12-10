using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;
using Webchat.Plataforma;

namespace Webchat.Administracao.Paginas;

/// <summary>RN-AD-01: e-mail e senha da plataforma. Usuário inativo não entra; sem permissão do webchat, também não.</summary>
public sealed class EntrarModel(
    IServiceProvider servicos, IOptions<PlataformaOptions> plataforma, LimiteDeTentativas limite, ILogger<EntrarModel> log) : PageModel
{
    public const string SenhaErrada = "E-mail ou senha incorretos.";
    public const string SemAcesso = "Seu usuário não tem acesso ao webchat. Fale com quem gerencia os usuários na SIDIM.";
    public const string AcessoRetirado = "Seu usuário não tem mais acesso ao webchat. Fale com quem gerencia os usuários na SIDIM.";
    public const string SessaoEncerrada = "Sua sessão terminou. Entre de novo.";
    public const string Indisponivel = "Não foi possível conferir o seu acesso agora. Tente de novo em alguns instantes.";
    public const string MuitasTentativas = "Muitas tentativas. Tente de novo em alguns minutos.";
    public const string SemPlataforma = "A administração ainda não está ligada à plataforma neste servidor.";

    public string? Aviso { get; private set; }
    public string? Email { get; private set; }
    public string Voltar { get; private set; } = "/conversas";

    public async Task<IActionResult> OnGetAsync(string? motivo, string? voltar)
    {
        Voltar = Destino(voltar);
        Aviso = motivo switch
        {
            "sem_acesso" => AcessoRetirado,
            "sessao_encerrada" => SessaoEncerrada,
            "indisponivel" => Indisponivel,
            _ => null,
        };

        // Já entrou (e continua com acesso): vai direto para as conversas.
        if (motivo is null && plataforma.Value.Configurada)
        {
            var atual = await HttpContext.AuthenticateAsync(ConfiguracaoDaAdministracao.Esquema);
            if (atual.Succeeded && ConfiguracaoDaAdministracao.Usuario(HttpContext) is not null) return LocalRedirect(Voltar);
        }
        return Page();
    }

    public async Task<IActionResult> OnPostAsync(string? email, string? senha, string? voltar)
    {
        Voltar = Destino(voltar);
        Email = (email ?? "").Trim();
        if (Email.Length > 200) Email = Email[..200];

        if (!plataforma.Value.Configurada)
        {
            Aviso = SemPlataforma;
            return Page();
        }
        var chave = AcessoDaSidim.NormalizarEmail(Email);
        if (!limite.Permitir(chave))
        {
            Aviso = MuitasTentativas;
            return Page();
        }

        ResultadoDoAcesso resultado;
        try
        {
            resultado = await servicos.GetRequiredService<AcessoDaSidim>().EntrarAsync(Email, senha, HttpContext.RequestAborted);
        }
        catch (Exception e) when (e is NpgsqlException or TimeoutException or InvalidOperationException)
        {
            log.LogWarning("Plataforma fora do ar no login: {Erro}.", e.GetType().Name);
            Aviso = Indisponivel;
            return Page();
        }

        switch (resultado.Situacao)
        {
            case SituacaoDoAcesso.Liberado:
                limite.Zerar(chave);
                await HttpContext.SignInAsync(ConfiguracaoDaAdministracao.Esquema,
                    ConfiguracaoDaAdministracao.Principal(resultado.Usuario!, resultado.Carimbo!),
                    new AuthenticationProperties { IsPersistent = false });
                log.LogInformation("Usuário {Usuario} entrou na administração.", resultado.Usuario!.Id);
                return LocalRedirect(Voltar);
            case SituacaoDoAcesso.SemAcesso:
                log.LogInformation("Login recusado: usuário sem permissão do webchat.");
                Aviso = SemAcesso;
                return Page();
            default:
                limite.RegistrarFalha(chave);
                log.LogInformation("Login recusado: e-mail ou senha incorretos, ou usuário inativo.");
                Aviso = SenhaErrada;
                return Page();
        }
    }

    /// <summary>Só caminhos do próprio webchat, nunca a página de login de novo.</summary>
    private string Destino(string? voltar) =>
        !string.IsNullOrEmpty(voltar) && Url.IsLocalUrl(voltar) && !voltar.StartsWith("/entrar", StringComparison.OrdinalIgnoreCase)
            ? voltar
            : "/conversas";
}
