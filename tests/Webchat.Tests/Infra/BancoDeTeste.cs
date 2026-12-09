using Npgsql;

namespace Webchat.Tests.Infra;

/// <summary>
/// Um banco PostgreSQL novo por execução dos testes, criado pelas migrações e apagado no fim.
/// Servidor em <c>WEBCHAT_TEST_DB</c> (padrão: o PostgreSQL local do desenvolvimento).
/// </summary>
public sealed class BancoDeTeste : IAsyncLifetime
{
    private readonly string _servidor = Environment.GetEnvironmentVariable("WEBCHAT_TEST_DB")
        ?? "Host=localhost;Username=webchat;Password=webchat;Database=postgres";

    public string Nome { get; } = "webchat_test_" + Guid.NewGuid().ToString("N")[..12];

    public string Conexao => new NpgsqlConnectionStringBuilder(_servidor) { Database = Nome, Pooling = true }.ConnectionString;

    public async Task InitializeAsync()
    {
        await using var conexao = new NpgsqlConnection(_servidor);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand($"CREATE DATABASE \"{Nome}\"", conexao);
        await comando.ExecuteNonQueryAsync();
    }

    public async Task DisposeAsync()
    {
        NpgsqlConnection.ClearAllPools();
        await using var conexao = new NpgsqlConnection(_servidor);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand($"DROP DATABASE IF EXISTS \"{Nome}\" WITH (FORCE)", conexao);
        await comando.ExecuteNonQueryAsync();
    }

    public async Task<T?> ValorAsync<T>(string sql, params object[] parametros)
    {
        await using var conexao = new NpgsqlConnection(Conexao);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        foreach (var p in parametros) comando.Parameters.Add(new NpgsqlParameter { Value = p });
        var valor = await comando.ExecuteScalarAsync();
        return valor is null or DBNull ? default : (T)valor;
    }

    public async Task<int> ExecutarAsync(string sql, params object[] parametros)
    {
        await using var conexao = new NpgsqlConnection(Conexao);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(sql, conexao);
        foreach (var p in parametros) comando.Parameters.Add(new NpgsqlParameter { Value = p });
        return await comando.ExecuteNonQueryAsync();
    }

    public async Task<List<string>> TiposDeEventoAsync(string protocolo)
    {
        await using var conexao = new NpgsqlConnection(Conexao);
        await conexao.OpenAsync();
        await using var comando = new NpgsqlCommand(
            "SELECT e.tipo FROM eventos e JOIN conversas c ON c.id = e.conversa_id WHERE c.protocolo = $1 ORDER BY e.id", conexao);
        comando.Parameters.Add(new NpgsqlParameter { Value = protocolo });
        var tipos = new List<string>();
        await using var leitor = await comando.ExecuteReaderAsync();
        while (await leitor.ReadAsync()) tipos.Add(leitor.GetString(0));
        return tipos;
    }
}

[CollectionDefinition(Nome)]
public sealed class ColecaoDoBanco : ICollectionFixture<BancoDeTeste>
{
    public const string Nome = "banco";
}
