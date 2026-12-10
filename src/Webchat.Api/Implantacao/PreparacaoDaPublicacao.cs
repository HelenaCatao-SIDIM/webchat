using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;
using Webchat.Dados;
using Webchat.Plataforma;

namespace Webchat.Implantacao;

/// <summary>
/// O que o <c>bin/deploy</c> roda com a publicação nova, antes de trocar a que está no ar (ADR-010):
/// <c>dotnet Webchat.Api.dll --preparar</c>. Confere a configuração (as mesmas conferências de quando o serviço
/// sobe) e a plataforma (as tabelas e colunas que o webchat lê, com as permissões do usuário de banco, ADR-003),
/// aplica as migrações do banco do webchat e grava o catálogo de permissões. Qualquer falha devolve 1 e o deploy
/// para com o serviço antigo rodando.
/// </summary>
public static class PreparacaoDaPublicacao
{
    public const string Argumento = "--preparar";

    /// <summary>Colunas que o webchat grava na plataforma e que o modelo de leitura não mapeia.</summary>
    private static readonly (string Tabela, string Coluna)[] ColunasGravadas = [("permissions", "updated_at")];

    /// <summary>O que o catálogo grava em <c>permissions</c> (<see cref="CatalogoDePermissoes.RegistrarAsync"/>).</summary>
    private static readonly (string Coluna, string Permissao)[] GravacoesDoCatalogo =
    [
        ("codigo", "INSERT"), ("produto", "INSERT"), ("grupo", "INSERT"), ("descricao", "INSERT"), ("ativa", "INSERT"),
        ("grupo", "UPDATE"), ("descricao", "UPDATE"), ("ativa", "UPDATE"), ("updated_at", "UPDATE"),
    ];

    public static async Task<int> RodarAsync(IServiceProvider servicos, CancellationToken ct = default)
    {
        var log = servicos.GetRequiredService<ILoggerFactory>().CreateLogger("Webchat.Preparacao");
        try
        {
            servicos.GetService<IStartupValidator>()?.Validate();
            log.LogInformation("Configuração conferida.");

            var plataforma = servicos.GetRequiredService<IOptions<PlataformaOptions>>().Value;
            await using var escopo = servicos.CreateAsyncScope();
            if (plataforma.Configurada)
            {
                var faltas = await ConferirPlataformaAsync(escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>(), ct);
                if (faltas.Count > 0)
                {
                    log.LogError(
                        "Faltam na plataforma, ou o usuário de banco do webchat não pode ler: {Faltas}. Confira se o SINC foi publicado antes (bin/deploy do SINC aplica PermissoesDoWebchatNaPlataforma).",
                        string.Join(", ", faltas));
                    return 1;
                }
                log.LogInformation("Plataforma conferida: as tabelas e colunas que o webchat usa estão lá.");
            }
            else
            {
                log.LogWarning("Plataforma não configurada (ConnectionStrings:Plataforma): conferência e catálogo pulados.");
            }

            var banco = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
            var pendentes = (await banco.Database.GetPendingMigrationsAsync(ct)).ToList();
            await banco.Database.MigrateAsync(ct);
            log.LogInformation("Banco do webchat: {Quantas} migrações aplicadas{Quais}.", pendentes.Count,
                pendentes.Count == 0 ? "" : " (" + string.Join(", ", pendentes) + ")");

            if (plataforma.Configurada)
            {
                var conexao = (NpgsqlConnection)escopo.ServiceProvider.GetRequiredService<PlataformaDbContext>().Database.GetDbConnection();
                if (conexao.State != System.Data.ConnectionState.Open) await conexao.OpenAsync(ct);
                await CatalogoDePermissoes.RegistrarAsync(conexao, ct);
                log.LogInformation("Catálogo de permissões gravado na plataforma ({Quantas}).", CatalogoDePermissoes.Itens.Count);
            }

            log.LogInformation("Publicação preparada.");
            return 0;
        }
        catch (OptionsValidationException e)
        {
            log.LogError("Configuração inválida: {Erro}", string.Join(" ", e.Failures));
            return 1;
        }
        catch (Exception e) when (e is NpgsqlException or InvalidOperationException or DbUpdateException or TimeoutException)
        {
            // Só o tipo e a mensagem: o Npgsql não põe a senha na mensagem.
            log.LogError("A preparação falhou: {Erro}.", e.GetType().Name + ": " + e.Message);
            return 1;
        }
    }

    /// <summary>
    /// Tabelas e colunas que o webchat usa na plataforma e que o usuário de banco dele não enxerga, e o que falta
    /// para gravar o catálogo. O
    /// <c>information_schema</c> só mostra as colunas em que o usuário tem alguma permissão, então isto confere ao
    /// mesmo tempo a estrutura (migrações do SINC) e as permissões (<c>PermissoesDoWebchatNaPlataforma</c>).
    /// </summary>
    public static async Task<IReadOnlyList<string>> ConferirPlataformaAsync(PlataformaDbContext db, CancellationToken ct)
    {
        var esperadas = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var entidade in db.Model.GetEntityTypes())
        {
            var tabela = entidade.GetTableName();
            if (tabela is null) continue;
            var loja = StoreObjectIdentifier.Table(tabela, entidade.GetSchema());
            foreach (var propriedade in entidade.GetProperties())
            {
                var coluna = propriedade.GetColumnName(loja);
                if (coluna is not null) esperadas.Add(tabela + "." + coluna);
            }
        }
        foreach (var (tabela, coluna) in ColunasGravadas) esperadas.Add(tabela + "." + coluna);

        var conexao = (NpgsqlConnection)db.Database.GetDbConnection();
        var abriuAqui = conexao.State != System.Data.ConnectionState.Open;
        if (abriuAqui) await conexao.OpenAsync(ct);
        try
        {
            await using var comando = new NpgsqlCommand(
                "SELECT table_name || '.' || column_name FROM information_schema.columns WHERE table_schema = 'public'", conexao);
            await using var leitor = await comando.ExecuteReaderAsync(ct);
            var existentes = new HashSet<string>(StringComparer.Ordinal);
            while (await leitor.ReadAsync(ct)) existentes.Add(leitor.GetString(0));
            await leitor.DisposeAsync();
            var faltas = esperadas.Where(e => !existentes.Contains(e)).ToList();
            if (faltas.Any(f => f.StartsWith("permissions.", StringComparison.Ordinal))) return faltas;

            // Gravar o catálogo: as colunas e a sequência que o SINC concede (PermissoesDoWebchatNaPlataforma).
            foreach (var (coluna, permissao) in GravacoesDoCatalogo)
            {
                await using var pode = new NpgsqlCommand("SELECT has_column_privilege('public.permissions', $1, $2)", conexao);
                pode.Parameters.Add(new NpgsqlParameter { Value = coluna });
                pode.Parameters.Add(new NpgsqlParameter { Value = permissao });
                if (!(bool)(await pode.ExecuteScalarAsync(ct))!)
                    faltas.Add($"permissions.{coluna} ({(permissao == "INSERT" ? "incluir" : "alterar")})");
            }
            await using var sequencia = new NpgsqlCommand(
                "SELECT to_regclass('public.permissions_id_seq') IS NOT NULL AND has_sequence_privilege('public.permissions_id_seq', 'USAGE')", conexao);
            if (!(bool)(await sequencia.ExecuteScalarAsync(ct))!) faltas.Add("permissions_id_seq (usar)");
            return faltas;
        }
        finally
        {
            if (abriuAqui) await conexao.CloseAsync();
        }
    }
}
