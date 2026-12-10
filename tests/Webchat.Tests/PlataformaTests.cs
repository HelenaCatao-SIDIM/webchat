using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Npgsql;
using Webchat.Plataforma;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>
/// O webchat na plataforma (ADR-003): o usuário de banco só pode o que o SINC concede, o contexto não tem migrações
/// nem grava, e o catálogo de permissões é gravado ao subir.
/// </summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class PlataformaTests(BancoDeTeste banco, PlataformaDeTeste plataforma) : IClassFixture<PlataformaDeTeste>
{
    private async Task Recusado(string sql)
    {
        var erro = await Assert.ThrowsAsync<PostgresException>(() => plataforma.ExecutarComoWebchatAsync(sql));
        Assert.Equal(PostgresErrorCodes.InsufficientPrivilege, erro.SqlState);
    }

    [Fact]
    public async Task O_usuario_de_banco_do_webchat_nao_grava_em_users_nem_le_sessions()
    {
        await plataforma.CriarUsuarioAsync("alvo-" + Guid.NewGuid().ToString("N")[..8] + "@sidim.com.br", "senha-123");

        await Recusado("INSERT INTO users (email_address, password_digest) VALUES ('invasor@sidim.com.br', 'x')");
        await Recusado("UPDATE users SET password_digest = 'x'");
        await Recusado("UPDATE users SET active = FALSE");
        await Recusado("DELETE FROM users");
        await Recusado("SELECT * FROM sessions");
        await Recusado("INSERT INTO user_roles (user_id, role_id) VALUES (1, 1)");
        await Recusado("INSERT INTO role_permissions (role_id, permission_id) VALUES (1, 1)");
        await Recusado("UPDATE client_users SET nome = 'x'");
        await Recusado("UPDATE permissions SET codigo = 'webchat.outra'");
        await Recusado("DELETE FROM permissions");
        await Recusado("CREATE TABLE do_webchat (id int)");

        // O que ele precisa, ele pode.
        await plataforma.ExecutarComoWebchatAsync(
            "SELECT 1 FROM users, roles, user_roles, role_permissions, permissions, erp_systems, customers, clients, client_users LIMIT 1");
    }

    [Fact]
    public async Task O_catalogo_e_gravado_ao_subir_sem_tocar_no_de_outros_produtos()
    {
        await plataforma.ExecutarAsync("""
            INSERT INTO permissions (codigo, produto, grupo, descricao) VALUES
              ('webchat.antiga', 'webchat', 'Webchat', 'Saiu do código'),
              ('reports.visitas', 'reports', 'Visitas', 'Do ReportS')
            ON CONFLICT (codigo) DO UPDATE SET ativa = TRUE
            """);
        await plataforma.ExecutarAsync("""
            INSERT INTO permissions (codigo, produto, grupo, descricao, ativa) VALUES ('webchat.conversas', 'webchat', 'Velho', 'Velha', FALSE)
            ON CONFLICT (codigo) DO UPDATE SET grupo = 'Velho', descricao = 'Velha', ativa = FALSE
            """);

        await using (var webchat = new FabricaDoWebchat(banco, plataforma: plataforma))
        {
            _ = webchat.Services; // sobe o serviço
        }

        Assert.Equal("Webchat|Ver as conversas do Sidinho e o caminho da IA|True",
            await plataforma.ValorAsync<string>("SELECT grupo || '|' || descricao || '|' || CASE WHEN ativa THEN 'True' ELSE 'False' END FROM permissions WHERE codigo = 'webchat.conversas'"));
        Assert.False(await plataforma.ValorAsync<bool>("SELECT ativa FROM permissions WHERE codigo = 'webchat.antiga'"));
        Assert.True(await plataforma.ValorAsync<bool>("SELECT ativa FROM permissions WHERE codigo = 'reports.visitas'"));
        var id = await plataforma.ValorAsync<long>("SELECT id FROM permissions WHERE codigo = 'webchat.conversas'");

        // De novo: nada muda, nem o id.
        await using (var webchat = new FabricaDoWebchat(banco, plataforma: plataforma))
        {
            _ = webchat.Services;
        }
        Assert.Equal(id, await plataforma.ValorAsync<long>("SELECT id FROM permissions WHERE codigo = 'webchat.conversas'"));
        Assert.Equal(1L, await plataforma.ValorAsync<long>("SELECT count(*) FROM permissions WHERE produto = 'webchat' AND ativa"));
    }

    [Fact]
    public async Task O_contexto_da_plataforma_nao_tem_migracoes_e_nao_grava()
    {
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);
        await using var escopo = webchat.Services.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>();

        Assert.Empty(db.Database.GetMigrations());
        Assert.Throws<InvalidOperationException>(() => db.SaveChanges());
        await Assert.ThrowsAsync<InvalidOperationException>(() => db.SaveChangesAsync());
        Assert.True(await db.Usuarios.CountAsync() >= 0);
    }

    [Fact]
    public async Task A_saude_mostra_a_plataforma()
    {
        await using var webchat = new FabricaDoWebchat(banco, plataforma: plataforma);

        var saude = await webchat.CreateClient().GetStringAsync("/api/v1/saude");

        Assert.Contains("\"plataforma\":\"ok\"", saude);
    }
}
