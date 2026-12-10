using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Options;
using Webchat.Ia;
using Webchat.Dados;
using Webchat.Implantacao;
using Webchat.Plataforma;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>
/// O <c>--preparar</c> que o <c>bin/deploy</c> roda antes de trocar a publicação (ADR-010): confere a configuração
/// e a plataforma, migra o banco do webchat e grava o catálogo; qualquer falha devolve 1.
/// </summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class ImplantacaoTests(BancoDeTeste banco, PlataformaDeTeste plataforma) : IClassFixture<PlataformaDeTeste>
{
    /// <summary>Sem nada rodando sozinho ao subir: o que acontece é só o que a preparação faz.</summary>
    private static Dictionary<string, string?> SoAPreparacao(string? conexaoDoWebchat = null)
    {
        var ajustes = new Dictionary<string, string?>
        {
            ["Banco:MigrarAoIniciar"] = "false",
            ["Trabalho:Ativo"] = "false",
            ["Plataforma:RegistrarCatalogoAoIniciar"] = "false",
        };
        if (conexaoDoWebchat is not null) ajustes["ConnectionStrings:Webchat"] = conexaoDoWebchat;
        return ajustes;
    }

    [Fact]
    public async Task Num_banco_novo_a_preparacao_migra_e_grava_o_catalogo()
    {
        var novo = new BancoDeTeste();
        await novo.InitializeAsync();
        try
        {
            await plataforma.ExecutarAsync("DELETE FROM permissions WHERE produto = 'webchat'");
            await using var webchat = new FabricaDoWebchat(banco, SoAPreparacao(novo.Conexao), plataforma: plataforma);

            Assert.Equal(0, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));

            await using (var escopo = webchat.Services.CreateAsyncScope())
            {
                var db = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
                Assert.Empty(await db.Database.GetPendingMigrationsAsync());
                Assert.Equal(0, await db.Conversas.CountAsync());
            }
            Assert.Equal(1L, await plataforma.ValorAsync<long>(
                "SELECT count(*) FROM permissions WHERE codigo = 'webchat.conversas' AND ativa"));
            Assert.Contains(webchat.Log, l => l.Contains("migrações aplicadas (") && l.Contains("Administracao"));

            // De novo, nada a fazer: é o que acontece em quase todo deploy.
            Assert.Equal(0, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));
            Assert.Contains(webchat.Log, l => l.Contains("0 migrações aplicadas."));
        }
        finally
        {
            await novo.DisposeAsync();
        }
    }

    [Fact]
    public async Task Em_producao_bastam_os_segredos_do_env_local_e_a_IA_do_SERP_e_o_SERPIA_na_propria_maquina()
    {
        // O que o .env.local do servidor leva (deploy/webchat.env.exemplo); o resto vem do appsettings.Production.json.
        var ajustes = SoAPreparacao();
        ajustes["Ias:serp:Simulada"] = null;
        ajustes["Ias:serp:AtrasoSimuladoMs"] = null;
        ajustes["Ias:serp:TempoLimiteSegundos"] = null;
        ajustes["Ias:serp:NomeDoSistema"] = null;
        ajustes["Ias:serp:Credencial"] = "credencial-do-webchat-no-serpia-com-mais-de-32";
        await using var webchat = new FabricaDoWebchat(banco, ajustes, ambiente: "Production", plataforma: plataforma);

        Assert.Equal(0, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));

        var serp = webchat.Services.GetRequiredService<IOptions<IasOptions>>().Value["serp"];
        Assert.False(serp.Simulada);
        Assert.Equal("SERP", serp.NomeDoSistema);
        Assert.Equal("http://127.0.0.1:3300/api/chat", serp.Endereco);
        Assert.Equal(200, serp.TempoLimiteSegundos);
    }

    [Fact]
    public async Task A_plataforma_completa_e_com_as_permissoes_do_SINC_passa_na_conferencia()
    {
        await using var webchat = new FabricaDoWebchat(banco, SoAPreparacao(), plataforma: plataforma);
        await using var escopo = webchat.Services.CreateAsyncScope();

        var faltas = await PreparacaoDaPublicacao.ConferirPlataformaAsync(
            escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>(), CancellationToken.None);

        Assert.Empty(faltas);
    }

    [Fact]
    public async Task Sem_poder_ler_uma_tabela_a_preparacao_para_e_diz_o_que_falta()
    {
        await using var webchat = new FabricaDoWebchat(banco, SoAPreparacao(), plataforma: plataforma);
        await plataforma.ExecutarAsync($"REVOKE SELECT ON client_users FROM {plataforma.Papel}");
        try
        {
            await using (var escopo = webchat.Services.CreateAsyncScope())
            {
                var faltas = await PreparacaoDaPublicacao.ConferirPlataformaAsync(
                    escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>(), CancellationToken.None);
                Assert.Contains("client_users.external_user_id", faltas);
                Assert.All(faltas, f => Assert.StartsWith("client_users.", f));
            }

            Assert.Equal(1, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));
            Assert.Contains(webchat.Log, l => l.Contains("Faltam na plataforma") && l.Contains("client_users.nome"));
        }
        finally
        {
            await plataforma.ExecutarAsync($"GRANT SELECT ON client_users TO {plataforma.Papel}");
        }
    }

    [Fact]
    public async Task Sem_poder_gravar_a_data_do_catalogo_a_preparacao_para()
    {
        await using var webchat = new FabricaDoWebchat(banco, SoAPreparacao(), plataforma: plataforma);
        await plataforma.ExecutarAsync($"REVOKE UPDATE ON permissions FROM {plataforma.Papel}");
        try
        {
            Assert.Equal(1, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));
            Assert.Contains(webchat.Log, l => l.Contains("Faltam na plataforma") && l.Contains("permissions.updated_at (alterar)"));
            Assert.DoesNotContain(webchat.Log, l => l.Contains("(incluir)"));
        }
        finally
        {
            await plataforma.ExecutarAsync($"GRANT UPDATE (grupo, descricao, ativa, updated_at) ON permissions TO {plataforma.Papel}");
        }
    }

    [Fact]
    public async Task Com_a_plataforma_fora_do_ar_a_preparacao_para()
    {
        var ajustes = SoAPreparacao();
        ajustes["ConnectionStrings:Plataforma"] = "Host=localhost;Port=1;Database=nenhuma;Username=webchat;Password=x;Timeout=2";
        await using var webchat = new FabricaDoWebchat(banco, ajustes);

        Assert.Equal(1, await PreparacaoDaPublicacao.RodarAsync(webchat.Services));
        Assert.Contains(webchat.Log, l => l.Contains("A preparação falhou"));
        Assert.DoesNotContain(webchat.Log, l => l.Contains("Password=x"));
    }
}
