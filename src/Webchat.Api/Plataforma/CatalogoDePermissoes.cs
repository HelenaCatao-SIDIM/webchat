using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;

namespace Webchat.Plataforma;

/// <summary>
/// As permissões do webchat (RN-AD-02, ADR-003), declaradas aqui e gravadas na plataforma a cada vez que o serviço
/// sobe (cada publicação sobe o serviço): código novo entra, descrição é atualizada, código que saiu fica inativo,
/// nunca apagado. O catálogo de outro produto não é tocado.
/// </summary>
public static class CatalogoDePermissoes
{
    public const string Produto = "webchat";
    public const string Conversas = "webchat.conversas";

    public sealed record Item(string Codigo, string Grupo, string Descricao);

    public static readonly IReadOnlyList<Item> Itens =
    [
        new(Conversas, "Webchat", "Ver as conversas do Sidinho e o caminho da IA"),
    ];

    public static readonly IReadOnlySet<string> Codigos = Itens.Select(i => i.Codigo).ToHashSet();

    /// <summary>
    /// Grava o catálogo numa transação. Usa só o que o usuário de banco do webchat pode: inserir
    /// (codigo, produto, grupo, descricao, ativa) e alterar (grupo, descricao, ativa, updated_at) em <c>permissions</c>.
    /// </summary>
    public static async Task RegistrarAsync(NpgsqlConnection conexao, CancellationToken ct)
    {
        await using var transacao = await conexao.BeginTransactionAsync(ct);
        foreach (var item in Itens)
        {
            await using var inserir = new NpgsqlCommand("""
                INSERT INTO permissions (codigo, produto, grupo, descricao, ativa) VALUES ($1, $2, $3, $4, TRUE)
                ON CONFLICT (codigo) DO UPDATE
                  SET grupo = EXCLUDED.grupo, descricao = EXCLUDED.descricao, ativa = TRUE, updated_at = now()
                  WHERE permissions.grupo IS DISTINCT FROM EXCLUDED.grupo
                     OR permissions.descricao IS DISTINCT FROM EXCLUDED.descricao
                     OR NOT permissions.ativa
                """, conexao, transacao);
            inserir.Parameters.Add(new NpgsqlParameter { Value = item.Codigo });
            inserir.Parameters.Add(new NpgsqlParameter { Value = Produto });
            inserir.Parameters.Add(new NpgsqlParameter { Value = item.Grupo });
            inserir.Parameters.Add(new NpgsqlParameter { Value = item.Descricao });
            await inserir.ExecuteNonQueryAsync(ct);
        }

        await using var desativar = new NpgsqlCommand("""
            UPDATE permissions SET ativa = FALSE, updated_at = now()
            WHERE produto = $1 AND ativa AND NOT (codigo = ANY($2))
            """, conexao, transacao);
        desativar.Parameters.Add(new NpgsqlParameter { Value = Produto });
        desativar.Parameters.Add(new NpgsqlParameter { Value = Codigos.ToArray() });
        await desativar.ExecuteNonQueryAsync(ct);

        await transacao.CommitAsync(ct);
    }
}

/// <summary>
/// Grava o catálogo ao subir o serviço. Sem a plataforma configurada, ou com ela fora do ar, só registra um aviso:
/// a janela do chat não depende da plataforma, e o Administrador já tem as permissões do catálogo mesmo antes
/// de gravadas (<see cref="AcessoDaSidim"/>).
/// </summary>
public sealed class RegistroDoCatalogo(
    IServiceScopeFactory escopos, IOptions<PlataformaOptions> opcoes, ILogger<RegistroDoCatalogo> log) : IHostedService
{
    public async Task StartAsync(CancellationToken cancellationToken)
    {
        if (!opcoes.Value.RegistrarCatalogoAoIniciar) return;

        await using var escopo = escopos.CreateAsyncScope();
        if (!opcoes.Value.Configurada)
        {
            log.LogWarning("Plataforma não configurada (ConnectionStrings:Plataforma): a administração fica fora e o catálogo de permissões não foi gravado.");
            return;
        }

        using var limite = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        limite.CancelAfter(TimeSpan.FromSeconds(15));
        try
        {
            var db = escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>();
            var conexao = (NpgsqlConnection)db.Database.GetDbConnection();
            await conexao.OpenAsync(limite.Token);
            await CatalogoDePermissoes.RegistrarAsync(conexao, limite.Token);
            log.LogInformation("{Quantas} permissões do webchat registradas na plataforma.", CatalogoDePermissoes.Itens.Count);
        }
        catch (Exception e) when (e is NpgsqlException or OperationCanceledException or InvalidOperationException)
        {
            log.LogWarning("Não foi possível gravar o catálogo de permissões na plataforma: {Erro}.", e.GetType().Name + ": " + e.Message);
        }
    }

    public Task StopAsync(CancellationToken cancellationToken) => Task.CompletedTask;
}
