using System.Data.Common;
using System.Globalization;
using System.Text;
using System.Text.Json;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;
using Webchat.Dados;
using Webchat.Dominio;

namespace Webchat.Administracao;

/// <summary>Filtros da lista de conversas (RN-AD-03). Datas no horário de Brasília.</summary>
public sealed record FiltroDeConversas(
    DateOnly? De = null,
    DateOnly? Ate = null,
    string? Sistema = null,
    string? TenantId = null,
    string? Origem = null,
    bool SoPrecisouDePessoa = false,
    bool SoNaoAjudou = false,
    int Pagina = 1);

public sealed record LinhaDaLista(
    long Id,
    string Protocolo,
    DateTimeOffset AbertaEm,
    string Sistema,
    string TenantId,
    string ExternalUserId,
    string Origem,
    string Situacao,
    string? Desfecho,
    bool PrecisouDePessoa,
    int Ajudou,
    int NaoAjudou);

/// <summary>Indicadores do período filtrado (RN-AD-04).</summary>
public sealed record Indicadores(
    int Conversas,
    int AbertasPorErro,
    int RespostasAvaliadas,
    int RespostasQueAjudaram,
    int PrecisaramDePessoa,
    double? TempoMedioDeRespostaMs,
    decimal CustoEstimadoUsd)
{
    public double? PercentualAjudou => RespostasAvaliadas == 0 ? null : 100.0 * RespostasQueAjudaram / RespostasAvaliadas;
    public double? PercentualPrecisouDePessoa => Conversas == 0 ? null : 100.0 * PrecisaramDePessoa / Conversas;
}

public sealed record PaginaDaLista(IReadOnlyList<LinhaDaLista> Linhas, bool TemMais, Indicadores Indicadores);

public sealed record ClienteComConversas(string Sistema, string TenantId);

/// <summary>Uma conversa inteira, para o detalhe (RN-AD-05). Só leitura (RN-AD-07).</summary>
public sealed record DetalheDaConversa(Conversa Conversa, IReadOnlyList<MensagemNoDetalhe> Mensagens);

public sealed record MensagemNoDetalhe(
    Mensagem Mensagem,
    string? MotivoDaFalha,
    string? MotivoDoEncaminhamento,
    bool TextoDescartado,
    CaminhoDaIa? Caminho);

/// <summary>A lista, os indicadores e o detalhe das conversas, lidos do banco do webchat.</summary>
public sealed class ConsultaDeConversas(WebchatDbContext db, IOptions<AdministracaoOptions> opcoes)
{
    public static readonly TimeZoneInfo Brasilia = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>"CH-000123", "ch-123", "123" e "000123" levam ao mesmo protocolo. Fora disso, nada.</summary>
    public static string? NormalizarProtocolo(string? digitado)
    {
        var texto = (digitado ?? "").Trim().ToUpperInvariant().Replace(" ", "");
        if (texto.StartsWith("CH-", StringComparison.Ordinal)) texto = texto[3..];
        else if (texto.StartsWith("CH", StringComparison.Ordinal)) texto = texto[2..];
        if (texto.Length is 0 or > 12 || !texto.All(char.IsAsciiDigit)) return null;
        var numero = texto.TrimStart('0');
        if (numero.Length == 0) return null;
        return "CH-" + numero.PadLeft(6, '0');
    }

    public async Task<string?> ProtocoloExisteAsync(string protocolo, CancellationToken ct) =>
        await db.Conversas.AsNoTracking().Where(c => c.Protocolo == protocolo).Select(c => c.Protocolo).FirstOrDefaultAsync(ct);

    public async Task<IReadOnlyList<string>> SistemasAsync(CancellationToken ct) =>
        await db.Conversas.AsNoTracking().Select(c => c.Sistema).Distinct().OrderBy(s => s).ToListAsync(ct);

    public async Task<IReadOnlyList<ClienteComConversas>> ClientesAsync(CancellationToken ct) =>
        (await db.Conversas.AsNoTracking()
            .Select(c => new { c.Sistema, c.TenantId }).Distinct()
            .OrderBy(c => c.Sistema).ThenBy(c => c.TenantId)
            .Take(1000)
            .ToListAsync(ct))
        .Select(c => new ClienteComConversas(c.Sistema, c.TenantId)).ToList();

    public async Task<PaginaDaLista> ListarAsync(FiltroDeConversas filtro, CancellationToken ct)
    {
        var porPagina = opcoes.Value.ConversasPorPagina;
        var pagina = Math.Max(1, filtro.Pagina);
        var (onde, parametros) = Condicoes(filtro);
        var conexao = await AbrirAsync(ct);

        var linhas = new List<LinhaDaLista>();
        await using (var lista = Comando(conexao, $"""
            SELECT c.id, c.protocolo, c.aberta_em, c.sistema, c.tenant_id, c.external_user_id, c.origem, c.situacao,
                   c.desfecho, c.precisou_de_pessoa,
                   (SELECT count(*) FROM mensagens m WHERE m.conversa_id = c.id AND m.avaliacao = '{Avaliacoes.Ajudou}')::int,
                   (SELECT count(*) FROM mensagens m WHERE m.conversa_id = c.id AND m.avaliacao = '{Avaliacoes.NaoAjudou}')::int
            FROM conversas c
            {onde}
            ORDER BY c.aberta_em DESC, c.id DESC
            LIMIT {porPagina + 1} OFFSET {(long)(pagina - 1) * porPagina}
            """, parametros))
        await using (var leitor = await lista.ExecuteReaderAsync(ct))
        {
            while (await leitor.ReadAsync(ct))
            {
                linhas.Add(new LinhaDaLista(
                    leitor.GetInt64(0), leitor.GetString(1), leitor.GetFieldValue<DateTimeOffset>(2), leitor.GetString(3),
                    leitor.GetString(4), leitor.GetString(5), leitor.GetString(6), leitor.GetString(7),
                    leitor.IsDBNull(8) ? null : leitor.GetString(8), leitor.GetBoolean(9), leitor.GetInt32(10), leitor.GetInt32(11)));
            }
        }

        var temMais = linhas.Count > porPagina;
        if (temMais) linhas.RemoveAt(linhas.Count - 1);
        return new PaginaDaLista(linhas, temMais, await IndicadoresAsync(conexao, onde, parametros, ct));
    }

    /// <summary>
    /// RN-AD-04. Tempo de resposta: quanto a IA levou para responder cada pergunta (o tempo medido pelo webchat na
    /// chamada, guardado na resposta). Custo: a soma do custo estimado que a IA informou em cada resultado.
    /// </summary>
    private static async Task<Indicadores> IndicadoresAsync(NpgsqlConnection conexao, string onde, List<NpgsqlParameter> parametros, CancellationToken ct)
    {
        await using var comando = Comando(conexao, $"""
            WITH filtradas AS (SELECT c.id, c.origem, c.precisou_de_pessoa FROM conversas c {onde}),
                 respostas AS (SELECT m.avaliacao, m.duracao_ms, m.resultado_ia FROM mensagens m JOIN filtradas f ON f.id = m.conversa_id
                               WHERE m.tipo IN ('{TiposDeMensagem.Resposta}', '{TiposDeMensagem.Encaminhamento}'))
            SELECT
              (SELECT count(*) FROM filtradas)::int,
              (SELECT count(*) FROM filtradas WHERE origem = '{Origens.ErroNaTela}')::int,
              (SELECT count(*) FROM respostas WHERE avaliacao IS NOT NULL)::int,
              (SELECT count(*) FROM respostas WHERE avaliacao = '{Avaliacoes.Ajudou}')::int,
              (SELECT count(*) FROM filtradas WHERE precisou_de_pessoa)::int,
              (SELECT avg(duracao_ms)::float8 FROM respostas WHERE duracao_ms IS NOT NULL),
              (SELECT coalesce(sum((resultado_ia -> 'metricas' ->> 'custoEstimadoUsd')::numeric), 0) FROM respostas
                WHERE jsonb_typeof(resultado_ia -> 'metricas' -> 'custoEstimadoUsd') = 'number')
            """, parametros);
        await using var leitor = await comando.ExecuteReaderAsync(ct);
        await leitor.ReadAsync(ct);
        return new Indicadores(
            leitor.GetInt32(0), leitor.GetInt32(1), leitor.GetInt32(2), leitor.GetInt32(3), leitor.GetInt32(4),
            leitor.IsDBNull(5) ? null : leitor.GetDouble(5),
            leitor.GetDecimal(6));
    }

    public async Task<DetalheDaConversa?> DetalheAsync(string protocolo, CancellationToken ct)
    {
        var conversa = await db.Conversas.AsNoTracking().FirstOrDefaultAsync(c => c.Protocolo == protocolo, ct);
        if (conversa is null) return null;

        var mensagens = await db.Mensagens.AsNoTracking().Where(m => m.ConversaId == conversa.Id).OrderBy(m => m.Id).ToListAsync(ct);
        var eventos = await db.Eventos.AsNoTracking()
            .Where(e => e.ConversaId == conversa.Id
                && (e.Tipo == TiposDeEvento.IaFalhou || e.Tipo == TiposDeEvento.PrecisaDePessoa || e.Tipo == TiposDeEvento.IaRespondeu))
            .OrderBy(e => e.Id)
            .ToListAsync(ct);

        // Por pergunta: o último motivo de falha, o motivo do encaminhamento e se o texto da IA foi descartado (RN-IA-05).
        var falhas = new Dictionary<long, string>();
        var motivos = new Dictionary<long, string>();
        var descartados = new HashSet<long>();
        foreach (var evento in eventos)
        {
            using var dados = JsonDocument.Parse(evento.Dados ?? "{}");
            var raiz = dados.RootElement;
            if (evento.Tipo == TiposDeEvento.IaFalhou && evento.MensagemId is long pergunta && Texto(raiz, "motivo") is { } falha)
                falhas[pergunta] = falha;
            else if (Numero(raiz, "pergunta_id") is long perguntaId)
            {
                if (evento.Tipo == TiposDeEvento.PrecisaDePessoa && Texto(raiz, "motivo") is { } motivo) motivos[perguntaId] = motivo;
                if (evento.Tipo == TiposDeEvento.IaRespondeu && raiz.TryGetProperty("texto_descartado", out var d) && d.ValueKind == JsonValueKind.True)
                    descartados.Add(perguntaId);
            }
        }

        var naTela = mensagens.Select(m =>
        {
            var pergunta = m.Tipo == TiposDeMensagem.Pergunta ? m.Id : m.PerguntaId;
            return new MensagemNoDetalhe(
                m,
                m.Tipo == TiposDeMensagem.Pergunta && m.SituacaoDaPergunta == SituacoesDaPergunta.Falhou ? falhas.GetValueOrDefault(m.Id) : null,
                pergunta is long p && m.Tipo is TiposDeMensagem.Resposta or TiposDeMensagem.Encaminhamento ? motivos.GetValueOrDefault(p) : null,
                pergunta is long q && m.ResultadoIa is not null && descartados.Contains(q),
                m.ResultadoIa is null ? null : CaminhoDaIa.Ler(m.ResultadoIa, m.DuracaoMs));
        }).ToList();

        return new DetalheDaConversa(conversa, naTela);
    }

    private static (string Onde, List<NpgsqlParameter> Parametros) Condicoes(FiltroDeConversas filtro)
    {
        var condicoes = new List<string>();
        var parametros = new List<NpgsqlParameter>();
        void Adicionar(string condicao, object valor)
        {
            parametros.Add(new NpgsqlParameter { Value = valor });
            condicoes.Add(condicao.Replace("@", "$" + parametros.Count.ToString(CultureInfo.InvariantCulture)));
        }

        if (filtro.De is DateOnly de) Adicionar("c.aberta_em >= @", InicioDoDia(de));
        if (filtro.Ate is DateOnly ate) Adicionar("c.aberta_em < @", InicioDoDia(ate.AddDays(1)));
        if (!string.IsNullOrEmpty(filtro.Sistema)) Adicionar("c.sistema = @", filtro.Sistema);
        if (!string.IsNullOrEmpty(filtro.TenantId)) Adicionar("c.tenant_id = @", filtro.TenantId);
        if (!string.IsNullOrEmpty(filtro.Origem)) Adicionar("c.origem = @", filtro.Origem);
        if (filtro.SoPrecisouDePessoa) condicoes.Add("c.precisou_de_pessoa");
        if (filtro.SoNaoAjudou)
            condicoes.Add($"EXISTS (SELECT 1 FROM mensagens m WHERE m.conversa_id = c.id AND m.avaliacao = '{Avaliacoes.NaoAjudou}')");

        var onde = new StringBuilder();
        if (condicoes.Count > 0) onde.Append("WHERE ").AppendJoin(" AND ", condicoes);
        return (onde.ToString(), parametros);
    }

    /// <summary>Meia-noite em Brasília, em UTC (o banco guarda UTC).</summary>
    public static DateTimeOffset InicioDoDia(DateOnly dia)
    {
        var local = dia.ToDateTime(TimeOnly.MinValue, DateTimeKind.Unspecified);
        return new DateTimeOffset(TimeZoneInfo.ConvertTimeToUtc(local, Brasilia), TimeSpan.Zero);
    }

    private async Task<NpgsqlConnection> AbrirAsync(CancellationToken ct)
    {
        var conexao = (NpgsqlConnection)db.Database.GetDbConnection();
        if (conexao.State != System.Data.ConnectionState.Open) await db.Database.OpenConnectionAsync(ct);
        return conexao;
    }

    private static NpgsqlCommand Comando(NpgsqlConnection conexao, string sql, List<NpgsqlParameter> parametros)
    {
        var comando = new NpgsqlCommand(sql, conexao);
        foreach (var p in parametros) comando.Parameters.Add(p.Clone());
        return comando;
    }

    private static string? Texto(JsonElement objeto, string nome) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long? Numero(JsonElement objeto, string nome) =>
        objeto.ValueKind == JsonValueKind.Object && objeto.TryGetProperty(nome, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out var n) ? n : null;
}
