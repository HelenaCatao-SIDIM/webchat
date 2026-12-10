using Npgsql;

namespace Webchat.Tests.Infra;

/// <summary>
/// Um banco <c>plataforma</c> descartável, com a estrutura que as migrações do SINC criam (<c>Plataforma/estrutura.sql</c>),
/// e um papel de banco com só o que o SINC concede ao webchat (<c>Plataforma/permissoes-do-webchat.sql</c>). O webchat
/// dos testes conecta com esse papel; os testes preparam os dados com o dono do banco. Precisa de um usuário de banco
/// com CREATEDB e CREATEROLE (o <c>webchat</c> local, AGENTS.md).
/// </summary>
public sealed class PlataformaDeTeste : IAsyncLifetime
{
    /// <summary>Senha gravada pelo SINC (<c>has_secure_password</c>, bcrypt do Ruby, custo 4): "senha-gravada-pelo-sinc".</summary>
    public const string ResumoDoSinc = "$2a$04$yhF6p0g7uJX9bjAjK2BlCeajetM/GmbDYsdWSZQ85dKblBSgsT91.";
    public const string SenhaDoResumoDoSinc = "senha-gravada-pelo-sinc";

    private readonly string _servidor = Environment.GetEnvironmentVariable("WEBCHAT_TEST_DB")
        ?? "Host=localhost;Username=webchat;Password=webchat;Database=postgres";

    private readonly string _id = Guid.NewGuid().ToString("N")[..12];
    private readonly string _senhaDoPapel = Guid.NewGuid().ToString("N");

    public string Nome => "plataforma_test_" + _id;
    public string Papel => "webchat_plat_" + _id;

    /// <summary>Como o webchat conecta: o papel com as permissões do SINC.</summary>
    public string Conexao => new NpgsqlConnectionStringBuilder(_servidor)
    {
        Database = Nome, Username = Papel, Password = _senhaDoPapel, Pooling = true,
    }.ConnectionString;

    /// <summary>O dono do banco, para preparar os dados como o SINC faria.</summary>
    public string ConexaoDoDono => new NpgsqlConnectionStringBuilder(_servidor) { Database = Nome, Pooling = false }.ConnectionString;

    public async Task InitializeAsync()
    {
        await using (var conexao = new NpgsqlConnection(_servidor))
        {
            await conexao.OpenAsync();
            await Executar(conexao, $"CREATE DATABASE \"{Nome}\"");
            await Executar(conexao, $"CREATE ROLE \"{Papel}\" LOGIN PASSWORD '{_senhaDoPapel}'");
        }

        var pasta = Path.Combine(AppContext.BaseDirectory, "Plataforma");
        await using var dono = new NpgsqlConnection(ConexaoDoDono);
        await dono.OpenAsync();
        await Executar(dono, await File.ReadAllTextAsync(Path.Combine(pasta, "estrutura.sql")));
        await Executar(dono, (await File.ReadAllTextAsync(Path.Combine(pasta, "permissoes-do-webchat.sql"))).Replace("{papel}", $"\"{Papel}\""));
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var conexao = new NpgsqlConnection(_servidor);
        await conexao.OpenAsync();
        await Executar(conexao, $"DROP DATABASE IF EXISTS \"{Nome}\" WITH (FORCE)");
        await Executar(conexao, $"DROP ROLE IF EXISTS \"{Papel}\"");
    }

    public async Task<T?> ValorAsync<T>(string sql, params object[] parametros)
    {
        await using var conexao = new NpgsqlConnection(ConexaoDoDono);
        await conexao.OpenAsync();
        await using var comando = Comando(conexao, sql, parametros);
        var valor = await comando.ExecuteScalarAsync();
        return valor is null or DBNull ? default : (T)valor;
    }

    public async Task<int> ExecutarAsync(string sql, params object[] parametros)
    {
        await using var conexao = new NpgsqlConnection(ConexaoDoDono);
        await conexao.OpenAsync();
        await using var comando = Comando(conexao, sql, parametros);
        return await comando.ExecuteNonQueryAsync();
    }

    /// <summary>Roda como o usuário de banco do webchat (para provar o que ele não pode).</summary>
    public async Task<int> ExecutarComoWebchatAsync(string sql)
    {
        await using var conexao = new NpgsqlConnection(Conexao);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        return await comando.ExecuteNonQueryAsync();
    }

    public Task<long> CriarSistemaAsync(string codigo, string nome) =>
        Id("INSERT INTO erp_systems (codigo, nome) VALUES ($1, $2) ON CONFLICT (codigo) DO UPDATE SET nome = EXCLUDED.nome RETURNING id",
            codigo, nome);

    /// <summary>Um tenant (sistema do cliente), ligado a um cliente com nome ou sem cliente.</summary>
    public async Task<long> CriarTenantAsync(string sistema, string tenantId, string? nomeDoCliente = null)
    {
        if (nomeDoCliente is null)
            return await Id("INSERT INTO clients (sistema, tenant_id, estado) VALUES ($1, $2, 'sem_cliente') RETURNING id", sistema, tenantId);
        var cliente = await Id("INSERT INTO customers (nome) VALUES ($1) RETURNING id", nomeDoCliente);
        return await Id("INSERT INTO clients (sistema, tenant_id, estado, customer_id) VALUES ($1, $2, 'vinculado', $3) RETURNING id",
            sistema, tenantId, cliente);
    }

    public Task<long> CriarPessoaAsync(long tenant, string externalUserId, string nome) =>
        Id("INSERT INTO client_users (client_id, external_user_id, nome, estado) VALUES ($1, $2, $3, 'confirmado') RETURNING id",
            tenant, externalUserId, nome);

    /// <summary>Um papel com as permissões dadas (criadas no catálogo se ainda não existirem).</summary>
    public async Task<long> CriarPapelAsync(string nome, bool protegido = false, params string[] permissoes)
    {
        var papel = await Id("INSERT INTO roles (nome, protegido) VALUES ($1, $2) RETURNING id", nome, protegido);
        foreach (var codigo in permissoes)
        {
            var produto = codigo.Split('.')[0];
            var permissao = await Id("""
                INSERT INTO permissions (codigo, produto, grupo, descricao) VALUES ($1, $2, 'Teste', 'Teste')
                ON CONFLICT (codigo) DO UPDATE SET codigo = EXCLUDED.codigo RETURNING id
                """, codigo, produto);
            await ExecutarAsync("INSERT INTO role_permissions (role_id, permission_id) VALUES ($1, $2)", papel, permissao);
        }
        return papel;
    }

    /// <summary>O Administrador da plataforma: protegido, sem nenhuma linha em <c>role_permissions</c>.</summary>
    public async Task<long> AdministradorAsync() =>
        await ValorAsync<long?>("SELECT id FROM roles WHERE protegido") ?? await CriarPapelAsync("Administrador", protegido: true);

    public async Task<long> CriarUsuarioAsync(string email, string senha, bool ativo = true, string? nome = null, params long[] papeis)
    {
        var resumo = BCrypt.Net.BCrypt.HashPassword(senha, 4);
        var usuario = await Id("INSERT INTO users (email_address, password_digest, active, nome) VALUES ($1, $2, $3, $4) RETURNING id",
            email.ToLowerInvariant(), resumo, ativo, (object?)nome ?? DBNull.Value);
        foreach (var papel in papeis)
            await ExecutarAsync("INSERT INTO user_roles (user_id, role_id) VALUES ($1, $2)", usuario, papel);
        return usuario;
    }

    private async Task<long> Id(string sql, params object[] parametros) => (await ValorAsync<long?>(sql, parametros))!.Value;

    private static NpgsqlCommand Comando(NpgsqlConnection conexao, string sql, object[] parametros)
    {
        var comando = new NpgsqlCommand(sql, conexao);
        foreach (var p in parametros) comando.Parameters.Add(new NpgsqlParameter { Value = p });
        return comando;
    }

    private static async Task Executar(NpgsqlConnection conexao, string sql)
    {
        await using var comando = new NpgsqlCommand(sql, conexao);
        await comando.ExecuteNonQueryAsync();
    }
}
