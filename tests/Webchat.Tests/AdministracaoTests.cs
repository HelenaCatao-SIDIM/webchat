using System.Net;
using Webchat.Administracao.Paginas;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>Login e permissões da administração (RN-AD-01, RN-AD-02, ADR-003), contra uma plataforma de teste.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class AdministracaoTests(BancoDeTeste banco, PlataformaDeTeste plataforma) : IClassFixture<PlataformaDeTeste>
{
    private static string Email() => "pessoa-" + Guid.NewGuid().ToString("N")[..10] + "@sidim.com.br";

    private async Task<(string Email, long Id, long Papel)> UsuarioComAcessoAsync(string senha = "senha-boa-123")
    {
        var papel = await plataforma.CriarPapelAsync("Suporte " + Guid.NewGuid().ToString("N")[..6], permissoes: "webchat.conversas");
        var email = Email();
        var id = await plataforma.CriarUsuarioAsync(email, senha, nome: "Pessoa do Suporte", papeis: papel);
        return (email, id, papel);
    }

    private static void IrParaOLogin(HttpResponseMessage resposta, string? motivo = null)
    {
        Assert.Equal(HttpStatusCode.Redirect, resposta.StatusCode);
        // Só o caminho, sem esquema nem host: atrás do nginx, o host da requisição é o do proxy.
        var destino = resposta.Headers.Location!.OriginalString;
        Assert.StartsWith("/entrar?", destino);
        if (motivo is not null) Assert.Contains("motivo=" + motivo, destino);
    }

    [Fact]
    public async Task Quem_tem_a_permissao_entra_e_ve_as_conversas()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();

        await admin.EntrarComSucessoAsync(email.ToUpperInvariant() + "  ", "senha-boa-123");
        var lista = await admin.PaginaAsync("/conversas");

        Assert.Contains("Conversas do Sidinho", lista);
        Assert.Contains("Pessoa do Suporte", lista);
    }

    [Fact]
    public async Task Senha_gravada_pelo_SINC_confere()
    {
        var papel = await plataforma.CriarPapelAsync("Leitura " + Guid.NewGuid().ToString("N")[..6], permissoes: "webchat.conversas");
        var email = Email();
        var id = await plataforma.CriarUsuarioAsync(email, "qualquer", papeis: papel);
        await plataforma.ExecutarAsync("UPDATE users SET password_digest = $1 WHERE id = $2", PlataformaDeTeste.ResumoDoSinc, id);
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);

        await webchat.Administracao().EntrarComSucessoAsync(email, PlataformaDeTeste.SenhaDoResumoDoSinc);
    }

    [Fact]
    public async Task Quem_nao_tem_permissao_do_webchat_e_recusado_no_login()
    {
        var papel = await plataforma.CriarPapelAsync("Só SINC " + Guid.NewGuid().ToString("N")[..6], permissoes: "sinc.admin");
        var email = Email();
        await plataforma.CriarUsuarioAsync(email, "senha-boa-123", papeis: papel);
        var semPapel = Email();
        await plataforma.CriarUsuarioAsync(semPapel, "senha-boa-123");
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();

        foreach (var quem in new[] { email, semPapel })
        {
            var resposta = await admin.EntrarAsync(quem, "senha-boa-123");
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains(EntrarModel.SemAcesso, WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));
            IrParaOLogin(await admin.Http.GetAsync("/conversas"));
        }
    }

    [Fact]
    public async Task Usuario_inativo_ou_senha_errada_nao_entram_com_a_mesma_resposta()
    {
        var papel = await plataforma.CriarPapelAsync("Inativos " + Guid.NewGuid().ToString("N")[..6], permissoes: "webchat.conversas");
        var inativo = Email();
        await plataforma.CriarUsuarioAsync(inativo, "senha-boa-123", ativo: false, papeis: papel);
        var (ativo, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();

        foreach (var (email, senha) in new[] { (inativo, "senha-boa-123"), (ativo, "senha-errada"), (Email(), "senha-boa-123") })
        {
            var resposta = await admin.EntrarAsync(email, senha);
            Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
            Assert.Contains(EntrarModel.SenhaErrada, WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));
            IrParaOLogin(await admin.Http.GetAsync("/conversas"));
        }

        // O e-mail de quem tentou não vai para o log.
        Assert.DoesNotContain(webchat.Log, linha => linha.Contains(inativo, StringComparison.OrdinalIgnoreCase));
    }

    [Fact]
    public async Task Revogar_a_permissao_no_SINC_vale_na_proxima_pagina()
    {
        var (email, _, papel) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();
        await admin.EntrarComSucessoAsync(email, "senha-boa-123");
        await admin.PaginaAsync("/conversas");

        // O SINC Admin tira a permissão do papel.
        await plataforma.ExecutarAsync("DELETE FROM role_permissions WHERE role_id = $1", papel);

        IrParaOLogin(await admin.Http.GetAsync("/conversas"), "sem_acesso");
        Assert.Contains(EntrarModel.AcessoRetirado, await admin.PaginaAsync("/entrar?motivo=sem_acesso"));

        // A sessão acabou: devolver a permissão não traz a sessão de volta, é preciso entrar de novo.
        await plataforma.ExecutarAsync(
            "INSERT INTO role_permissions (role_id, permission_id) SELECT $1, id FROM permissions WHERE codigo = 'webchat.conversas'", papel);
        IrParaOLogin(await admin.Http.GetAsync("/conversas"));
    }

    [Fact]
    public async Task Desativar_a_permissao_no_catalogo_tambem_tira_o_acesso()
    {
        var (email, _, papel) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();
        await admin.EntrarComSucessoAsync(email, "senha-boa-123");

        // Outro papel, com uma permissão de outro produto: não conta.
        await plataforma.ExecutarAsync(
            "INSERT INTO role_permissions (role_id, permission_id) SELECT $1, id FROM permissions WHERE codigo = 'sinc.admin'", papel);
        await plataforma.ExecutarAsync("UPDATE permissions SET ativa = FALSE WHERE codigo = 'webchat.conversas'");
        try
        {
            IrParaOLogin(await admin.Http.GetAsync("/conversas"), "sem_acesso");
        }
        finally
        {
            await plataforma.ExecutarAsync("UPDATE permissions SET ativa = TRUE WHERE codigo = 'webchat.conversas'");
        }
    }

    [Fact]
    public async Task Usuario_desativado_ou_com_a_senha_trocada_no_SINC_perde_a_sessao()
    {
        var (desativado, idDesativado, _) = await UsuarioComAcessoAsync();
        var (trocou, idTrocou, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var adminDesativado = webchat.Administracao();
        var adminTrocou = webchat.Administracao();
        await adminDesativado.EntrarComSucessoAsync(desativado, "senha-boa-123");
        await adminTrocou.EntrarComSucessoAsync(trocou, "senha-boa-123");

        await plataforma.ExecutarAsync("UPDATE users SET active = FALSE WHERE id = $1", idDesativado);
        await plataforma.ExecutarAsync("UPDATE users SET password_digest = $1 WHERE id = $2",
            BCrypt.Net.BCrypt.HashPassword("senha-nova-456", 4), idTrocou);

        IrParaOLogin(await adminDesativado.Http.GetAsync("/conversas"), "sessao_encerrada");
        IrParaOLogin(await adminTrocou.Http.GetAsync("/conversas"), "sessao_encerrada");
        await adminTrocou.EntrarComSucessoAsync(trocou, "senha-nova-456");
    }

    [Fact]
    public async Task O_Administrador_entra_sem_linha_em_role_permissions()
    {
        var administrador = await plataforma.AdministradorAsync();
        Assert.Equal(0L, await plataforma.ValorAsync<long>("SELECT count(*) FROM role_permissions WHERE role_id = $1", administrador));
        var email = Email();
        await plataforma.CriarUsuarioAsync(email, "senha-boa-123", nome: "Administradora", papeis: administrador);
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();

        await admin.EntrarComSucessoAsync(email, "senha-boa-123");
        Assert.Contains("Administradora", await admin.PaginaAsync("/conversas"));
    }

    [Fact]
    public async Task Sem_login_a_administracao_manda_para_o_login_e_volta_depois()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();

        var resposta = await admin.Http.GetAsync("/conversas?origem=bolinha");
        IrParaOLogin(resposta);
        Assert.Contains("voltar=%2Fconversas%3Forigem%3Dbolinha", resposta.Headers.Location!.ToString());
        IrParaOLogin(await admin.Http.GetAsync("/conversas/CH-000001"));
        Assert.Equal("/conversas", (await admin.Http.GetAsync("/")).Headers.Location?.OriginalString);

        var entrou = await admin.EntrarAsync(email, "senha-boa-123", voltar: "/conversas?origem=bolinha");
        Assert.Equal("/conversas?origem=bolinha", entrou.Headers.Location?.OriginalString);

        // Endereço de fora não serve de destino.
        await admin.SairAsync();
        var defora = await admin.EntrarAsync(email, "senha-boa-123", voltar: "https://exemplo.invalid/roubo");
        Assert.Equal("/conversas", defora.Headers.Location?.OriginalString);
    }

    [Fact]
    public async Task Sair_encerra_a_sessao()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();
        await admin.EntrarComSucessoAsync(email, "senha-boa-123");

        var saiu = await admin.SairAsync();

        Assert.Equal("/entrar", saiu.Headers.Location?.OriginalString);
        IrParaOLogin(await admin.Http.GetAsync("/conversas"));
    }

    [Fact]
    public async Task Formulario_sem_o_token_e_recusado()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);

        var resposta = await webchat.Administracao().Http.PostAsync("/entrar",
            new FormUrlEncodedContent(new Dictionary<string, string> { ["email"] = email, ["senha"] = "senha-boa-123" }));

        Assert.Equal(HttpStatusCode.BadRequest, resposta.StatusCode);
    }

    [Fact]
    public async Task Muitas_tentativas_com_o_mesmo_email_esperam()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        var (outro, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma,
            ajustes: new() { ["Administracao:TentativasDeLogin"] = "2" });
        var admin = webchat.Administracao();

        await admin.EntrarAsync(email, "errada-1");
        await admin.EntrarAsync(email, "errada-2");
        var terceira = await admin.EntrarAsync(email, "senha-boa-123");

        Assert.Contains(EntrarModel.MuitasTentativas, WebUtility.HtmlDecode(await terceira.Content.ReadAsStringAsync()));
        IrParaOLogin(await admin.Http.GetAsync("/conversas"));

        // O limite é por e-mail: os outros continuam entrando.
        await admin.EntrarComSucessoAsync(outro, "senha-boa-123");
    }

    [Fact]
    public async Task Paginas_da_administracao_nao_abrem_em_quadro_nem_ficam_em_cache()
    {
        var (email, _, _) = await UsuarioComAcessoAsync();
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        var admin = webchat.Administracao();
        await admin.EntrarComSucessoAsync(email, "senha-boa-123");

        foreach (var caminho in new[] { "/entrar", "/conversas" })
        {
            var resposta = await admin.Http.GetAsync(caminho);
            Assert.Equal("DENY", resposta.Headers.GetValues("X-Frame-Options").Single());
            var csp = resposta.Headers.GetValues("Content-Security-Policy").Single();
            Assert.Contains("frame-ancestors 'none'", csp);
            Assert.Contains("default-src 'none'", csp);
            Assert.DoesNotContain("script-src", csp);
            Assert.Contains("no-store", resposta.Headers.CacheControl!.ToString());
        }
    }

    [Fact]
    public void Em_producao_o_servico_nao_sobe_sem_a_plataforma()
    {
        using var app = new FabricaDoWebchat(banco, ambiente: "Production", ajustes: new()
        {
            ["ConnectionStrings:Plataforma"] = "",
            ["Ias:serp:Simulada"] = "false",
            ["Ias:serp:Endereco"] = "https://serpia.sidim.com.br/api/chat",
            ["Ias:serp:Credencial"] = "credencial-de-producao-com-mais-de-32-caracteres",
            ["Passe:Segredo"] = "segredo-de-producao-dos-testes-com-mais-de-32-bytes",
        });

        var erro = Assert.ThrowsAny<Microsoft.Extensions.Options.OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("ConnectionStrings:Plataforma", erro.Message);
    }

    [Fact]
    public async Task Sem_a_plataforma_configurada_a_janela_funciona_e_a_administracao_avisa()
    {
        await using var webchat = new FabricaDoWebchat(banco);
        var admin = webchat.Administracao();

        var resposta = await admin.EntrarAsync("alguem@sidim.com.br", "qualquer");
        Assert.Contains(EntrarModel.SemPlataforma, WebUtility.HtmlDecode(await resposta.Content.ReadAsStringAsync()));
        var saude = await webchat.CreateClient().GetStringAsync("/api/v1/saude");
        Assert.Contains("\"plataforma\":\"sem_configuracao\"", saude);
        await webchat.Janela().PerguntarEEsperarAsync("A janela não depende da plataforma?");
    }
}
