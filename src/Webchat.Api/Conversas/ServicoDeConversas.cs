using System.Globalization;
using System.Linq.Expressions;
using System.Text;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Npgsql;
using Webchat.Configuracao;
using Webchat.Dados;
using Webchat.Dominio;
using Webchat.Ia;
using Webchat.Trabalho;

namespace Webchat.Conversas;

/// <summary>
/// Regras da conversa (Especificação 5). Nunca chama a IA: grava a pergunta como pendente e avisa o trabalhador (ADR-006).
/// </summary>
public sealed class ServicoDeConversas(
    WebchatDbContext db,
    IOptionsSnapshot<ChatOptions> opcoes,
    CatalogoDeIas ias,
    SinalDePerguntas sinal,
    TimeProvider relogio)
{
    private const int MensagensNaJanela = 200;
    private static readonly CultureInfo PtBr = CultureInfo.GetCultureInfo("pt-BR");

    private ChatOptions Chat => opcoes.Value;

    public async Task<EstadoDaJanela> EstadoAsync(Pessoa pessoa, CancellationToken ct)
    {
        await EncerrarInativasAsync(pessoa, ct);
        return await MontarEstadoAsync(pessoa, ct);
    }

    /// <summary>RN-CV-02, RN-CV-04, RN-CV-10. A conversa só é gravada na primeira pergunta.</summary>
    public async Task<EstadoDaJanela> PerguntarAsync(Pessoa pessoa, PerguntaEnviada pedido, CancellationToken ct)
    {
        var texto = Limpar(pedido.Texto);
        if (texto.Length == 0)
            throw new ErroDoChat(StatusCodes.Status400BadRequest, "texto_vazio", Chat.Textos.MensagemVazia);
        if (texto.Length > Chat.TamanhoMaximoMensagem)
        {
            throw new ErroDoChat(StatusCodes.Status400BadRequest, "mensagem_grande",
                Chat.Textos.MensagemGrande.Replace("{limite}", Chat.TamanhoMaximoMensagem.ToString("N0", PtBr)));
        }

        await EncerrarInativasAsync(pessoa, ct);

        // Duas abas abrindo a primeira conversa ao mesmo tempo: o índice único recusa a segunda, que tenta de novo e
        // encontra a conversa criada pela primeira.
        for (var vez = 1; ; vez++)
        {
            try
            {
                if (await GravarPerguntaAsync(pessoa, texto, pedido.ChaveDeEnvio, ct)) sinal.Avisar();
                break;
            }
            catch (DbUpdateException e) when (vez == 1 && e.InnerException is PostgresException { SqlState: PostgresErrorCodes.UniqueViolation })
            {
                db.ChangeTracker.Clear();
            }
        }

        return await MontarEstadoAsync(pessoa, ct);
    }

    /// <summary>Devolve <c>false</c> quando o mesmo envio já tinha sido gravado (chave de envio repetida).</summary>
    private async Task<bool> GravarPerguntaAsync(Pessoa pessoa, string texto, Guid? chave, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var agora = relogio.GetUtcNow();
        var conversa = await AbertaComTravaAsync(pessoa, ct);

        if (conversa is not null)
        {
            if (chave is not null && await db.Mensagens.AnyAsync(m => m.ConversaId == conversa.Id && m.ChaveDeEnvio == chave, ct))
                return false;
            if (await db.Mensagens.AnyAsync(m => m.ConversaId == conversa.Id && m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente, ct))
                throw PerguntaPendente(Chat.Textos.PerguntaPendente);
        }

        var umaHoraAtras = agora.AddHours(-1);
        var feitas = await db.Mensagens.CountAsync(m =>
            m.Tipo == TiposDeMensagem.Pergunta && m.EnviadaEm > umaHoraAtras
            && m.Conversa.Sistema == pessoa.Sistema && m.Conversa.TenantId == pessoa.TenantId
            && m.Conversa.ExternalUserId == pessoa.ExternalUserId, ct);
        if (feitas >= Chat.PerguntasPorHora)
            throw new ErroDoChat(StatusCodes.Status429TooManyRequests, "muitas_perguntas", Chat.Textos.MuitasPerguntas);

        if (conversa is null)
        {
            conversa = new Conversa
            {
                Sistema = pessoa.Sistema,
                TenantId = pessoa.TenantId,
                ExternalUserId = pessoa.ExternalUserId,
                Origem = Origens.Bolinha,
                Situacao = Situacoes.Aberta,
                AbertaEm = agora,
                UltimaMensagemEm = agora,
            };
            conversa.Mensagens.Add(new Mensagem
            {
                Remetente = Remetentes.Sidinho,
                Tipo = TiposDeMensagem.Saudacao,
                Texto = Saudacao(pessoa.Sistema),
                EnviadaEm = agora,
            });
            db.Conversas.Add(conversa);
            await db.SaveChangesAsync(ct);
            db.Eventos.Add(Evento(conversa.Id, null, TiposDeEvento.Aberta, Autores.Pessoa, agora, new { origem = Origens.Bolinha }));
        }

        var pergunta = new Mensagem
        {
            ConversaId = conversa.Id,
            Remetente = Remetentes.Pessoa,
            Tipo = TiposDeMensagem.Pergunta,
            Texto = texto,
            EnviadaEm = agora,
            ChaveDeEnvio = chave,
            SituacaoDaPergunta = SituacoesDaPergunta.Pendente,
            PendenteDesde = agora,
        };
        db.Mensagens.Add(pergunta);
        conversa.UltimaMensagemEm = agora;
        await db.SaveChangesAsync(ct);

        db.Eventos.Add(Evento(conversa.Id, pergunta.Id, TiposDeEvento.PerguntaEnviada, Autores.Pessoa, agora,
            new { tamanho = texto.Length }));
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);
        return true;
    }

    /// <summary>RN-CV-07: uma avaliação por resposta com texto da IA.</summary>
    public async Task<EstadoDaJanela> AvaliarAsync(Pessoa pessoa, long mensagemId, AvaliacaoEnviada pedido, CancellationToken ct)
    {
        var valor = pedido.Avaliacao;
        if (!Avaliacoes.Valida(valor))
            throw new ErroDoChat(StatusCodes.Status400BadRequest, "avaliacao_invalida", Chat.Textos.AvaliacaoInvalida);

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var mensagem = await db.Mensagens.Where(DaPessoa(pessoa)).SingleOrDefaultAsync(m => m.Id == mensagemId, ct)
            ?? throw ErroDoChat.NaoEncontrada(Chat.Textos.NaoEncontrada);
        if (!Avaliavel(mensagem))
            throw new ErroDoChat(StatusCodes.Status409Conflict, "nao_avaliavel", Chat.Textos.NaoAvaliavel);

        var agora = relogio.GetUtcNow();
        var gravadas = await db.Mensagens
            .Where(m => m.Id == mensagemId && m.Avaliacao == null)
            .ExecuteUpdateAsync(s => s.SetProperty(m => m.Avaliacao, valor).SetProperty(m => m.AvaliadaEm, agora), ct);

        if (gravadas == 0)
        {
            await db.Entry(mensagem).ReloadAsync(ct);
            if (mensagem.Avaliacao != valor)
                throw new ErroDoChat(StatusCodes.Status409Conflict, "ja_avaliada", Chat.Textos.JaAvaliada);
        }
        else
        {
            db.Eventos.Add(Evento(mensagem.ConversaId, mensagem.Id, TiposDeEvento.Avaliada, Autores.Pessoa, agora, new { avaliacao = valor }));
            await db.SaveChangesAsync(ct);
        }

        await transacao.CommitAsync(ct);
        return await MontarEstadoAsync(pessoa, ct);
    }

    /// <summary>RN-CV-09: reenvia a mesma pergunta. Só a última pergunta da conversa aberta, e só se falhou.</summary>
    public async Task<EstadoDaJanela> TentarDeNovoAsync(Pessoa pessoa, long mensagemId, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var conversa = await AbertaComTravaAsync(pessoa, ct) ?? throw ErroDoChat.NaoEncontrada(Chat.Textos.NaoEncontrada);
        var pergunta = await db.Mensagens.SingleOrDefaultAsync(
            m => m.Id == mensagemId && m.ConversaId == conversa.Id && m.Tipo == TiposDeMensagem.Pergunta, ct)
            ?? throw ErroDoChat.NaoEncontrada(Chat.Textos.NaoEncontrada);

        if (await db.Mensagens.AnyAsync(m => m.ConversaId == conversa.Id && m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente, ct))
            throw PerguntaPendente(Chat.Textos.PerguntaPendente);

        var ultima = await db.Mensagens
            .Where(m => m.ConversaId == conversa.Id && m.Tipo == TiposDeMensagem.Pergunta)
            .MaxAsync(m => m.Id, ct);
        if (pergunta.SituacaoDaPergunta != SituacoesDaPergunta.Falhou || ultima != pergunta.Id)
        {
            throw new ErroDoChat(StatusCodes.Status409Conflict, "nao_pode_tentar", Chat.Textos.SoAUltimaPergunta);
        }

        var agora = relogio.GetUtcNow();
        pergunta.SituacaoDaPergunta = SituacoesDaPergunta.Pendente;
        pergunta.PendenteDesde = agora;
        pergunta.ProcessandoDesde = null;
        conversa.UltimaMensagemEm = agora;
        db.Eventos.Add(Evento(conversa.Id, pergunta.Id, TiposDeEvento.PerguntaEnviada, Autores.Pessoa, agora,
            new { tamanho = pergunta.Texto.Length, nova_tentativa = true }));
        await db.SaveChangesAsync(ct);
        await transacao.CommitAsync(ct);

        sinal.Avisar();
        return await MontarEstadoAsync(pessoa, ct);
    }

    /// <summary>RN-CV-11: "Nova conversa" encerra a aberta; a próxima pergunta começa outra.</summary>
    public async Task<EstadoDaJanela> NovaConversaAsync(Pessoa pessoa, CancellationToken ct)
    {
        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var conversa = await AbertaComTravaAsync(pessoa, ct);
        if (conversa is not null)
        {
            if (await db.Mensagens.AnyAsync(m => m.ConversaId == conversa.Id && m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente, ct))
                throw PerguntaPendente(Chat.Textos.NovaConversaPendente);

            var agora = relogio.GetUtcNow();
            conversa.Situacao = Situacoes.Encerrada;
            conversa.Desfecho = Desfechos.NovaConversa;
            conversa.EncerradaEm = agora;
            db.Eventos.Add(Evento(conversa.Id, null, TiposDeEvento.Encerrada, Autores.Pessoa, agora,
                new { desfecho = Desfechos.NovaConversa }));
            await db.SaveChangesAsync(ct);
        }

        await transacao.CommitAsync(ct);
        return await MontarEstadoAsync(pessoa, ct);
    }

    /// <summary>
    /// RN-CV-11: encerra as conversas abertas sem mensagem além do limite de inatividade e sem pergunta pendente.
    /// Com <paramref name="pessoa"/>, só a dela (ao abrir a janela); sem, todas (rotina do trabalhador).
    /// </summary>
    public async Task<int> EncerrarInativasAsync(Pessoa? pessoa, CancellationToken ct)
    {
        var agora = relogio.GetUtcNow();
        var limite = agora.AddMinutes(-Chat.InatividadeMinutos);

        await using var transacao = await db.Database.BeginTransactionAsync(ct);
        var encerradas = pessoa is null
            ? await db.Database.SqlQuery<long>($"""
                UPDATE conversas c
                SET situacao = 'encerrada', desfecho = 'inativa', encerrada_em = {agora}
                WHERE c.situacao = 'aberta' AND c.ultima_mensagem_em < {limite}
                  AND NOT EXISTS (SELECT 1 FROM mensagens m WHERE m.conversa_id = c.id AND m.situacao_da_pergunta = 'pendente')
                RETURNING c.id AS "Value"
                """).ToListAsync(ct)
            : await db.Database.SqlQuery<long>($"""
                UPDATE conversas c
                SET situacao = 'encerrada', desfecho = 'inativa', encerrada_em = {agora}
                WHERE c.situacao = 'aberta' AND c.ultima_mensagem_em < {limite}
                  AND c.sistema = {pessoa.Sistema} AND c.tenant_id = {pessoa.TenantId} AND c.external_user_id = {pessoa.ExternalUserId}
                  AND NOT EXISTS (SELECT 1 FROM mensagens m WHERE m.conversa_id = c.id AND m.situacao_da_pergunta = 'pendente')
                RETURNING c.id AS "Value"
                """).ToListAsync(ct);

        foreach (var id in encerradas)
            db.Eventos.Add(Evento(id, null, TiposDeEvento.Encerrada, Autores.Sistema, agora, new { desfecho = Desfechos.Inativa }));
        if (encerradas.Count > 0) await db.SaveChangesAsync(ct);

        await transacao.CommitAsync(ct);
        return encerradas.Count;
    }

    public string NomeDoSistema(string sistema)
    {
        var nome = ias.Configuracao(sistema)?.NomeDoSistema;
        return string.IsNullOrWhiteSpace(nome) ? sistema.ToUpperInvariant() : nome.Trim();
    }

    private string Saudacao(string sistema) => Chat.Textos.Saudacao.Replace("{sistema}", NomeDoSistema(sistema));

    private async Task<EstadoDaJanela> MontarEstadoAsync(Pessoa pessoa, CancellationToken ct)
    {
        db.ChangeTracker.Clear();
        var conversa = await db.Conversas.AsNoTracking()
            .Where(DaPessoaConversa(pessoa))
            .SingleOrDefaultAsync(c => c.Situacao == Situacoes.Aberta, ct);

        ConversaDaJanela? daJanela = null;
        if (conversa is not null)
        {
            var mensagens = await db.Mensagens.AsNoTracking()
                .Where(m => m.ConversaId == conversa.Id)
                .OrderByDescending(m => m.Id)
                .Take(MensagensNaJanela)
                .ToListAsync(ct);
            mensagens.Reverse();

            var agora = relogio.GetUtcNow();
            var ultimaPergunta = mensagens.LastOrDefault(m => m.Tipo == TiposDeMensagem.Pergunta);
            var aguardando = mensagens.Any(m => m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente);
            var ultimoEncaminhamento = mensagens.LastOrDefault(m => m.Tipo == TiposDeMensagem.Encaminhamento);
            var suporte = ultimoEncaminhamento is null
                ? null
                : await SuporteAsync(conversa, ultimoEncaminhamento.Id, NomeDoSistema(pessoa.Sistema), ct);

            daJanela = new ConversaDaJanela(conversa.Protocolo, aguardando, mensagens.Select(m => new MensagemDaJanela(
                m.Id,
                m.Remetente,
                m.Tipo,
                m.Texto,
                m.EnviadaEm,
                m.SituacaoDaPergunta,
                m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente && m.PendenteDesde is { } desde
                    ? (int)Math.Max(0, (agora - desde).TotalSeconds)
                    : null,
                m.SituacaoDaPergunta == SituacoesDaPergunta.Falhou && m == ultimaPergunta && !aguardando,
                Avaliavel(m),
                m.Avaliacao,
                m == ultimoEncaminhamento ? suporte : null)).ToList());
        }

        var nome = NomeDoSistema(pessoa.Sistema);
        return new EstadoDaJanela(
            new SistemaDaJanela(pessoa.Sistema, nome),
            Saudacao(pessoa.Sistema),
            Textos(),
            Chat.TamanhoMaximoMensagem,
            Chat.SegundosParaAvisoDeDemora,
            Chat.ConsultaACadaMs,
            daJanela);
    }

    private TextosDaJanela Textos()
    {
        var t = Chat.Textos;
        var r = t.ResumoParaSuporte;
        return new TextosDaJanela(t.Falha, t.Demora, t.Indisponivel, t.FalhaDeConexao,
            r.Convite, r.BotaoWhatsApp, r.BotaoCopiar, r.Copiado, r.CopieManualmente);
    }

    /// <summary>
    /// ADR-011: o resumo para o suporte, com as perguntas da pessoa até o encaminhamento, e o link do WhatsApp.
    /// Só o último encaminhamento da conversa leva os botões.
    /// </summary>
    private async Task<SuporteDaJanela> SuporteAsync(Conversa conversa, long encaminhamentoId, string sistema, CancellationToken ct)
    {
        var perguntas = await db.Mensagens.AsNoTracking()
            .Where(m => m.ConversaId == conversa.Id && m.Tipo == TiposDeMensagem.Pergunta && m.Id < encaminhamentoId)
            .OrderByDescending(m => m.Id)
            .Take(20)
            .Select(m => m.Texto)
            .ToListAsync(ct);
        perguntas.Reverse();

        var resumo = Encaminhamento.Resumo(Chat.Textos.ResumoParaSuporte.Modelo, sistema, conversa.Protocolo, perguntas);
        return new SuporteDaJanela(resumo, Encaminhamento.LinkDoWhatsApp(Chat.WhatsAppDoSuporte, resumo));
    }

    private async Task<Conversa?> AbertaComTravaAsync(Pessoa pessoa, CancellationToken ct)
    {
        var abertas = await db.Conversas.FromSql($"""
            SELECT * FROM conversas
            WHERE sistema = {pessoa.Sistema} AND tenant_id = {pessoa.TenantId} AND external_user_id = {pessoa.ExternalUserId}
              AND situacao = 'aberta'
            FOR UPDATE
            """).ToListAsync(ct);
        return abertas.SingleOrDefault();
    }

    private static bool Avaliavel(Mensagem m) =>
        m.Tipo == TiposDeMensagem.Resposta && m.Remetente == Remetentes.Sidinho && m.Texto.Length > 0;

    private static ErroDoChat PerguntaPendente(string texto) =>
        new(StatusCodes.Status409Conflict, "pergunta_pendente", texto);

    private static Expression<Func<Conversa, bool>> DaPessoaConversa(Pessoa p) =>
        c => c.Sistema == p.Sistema && c.TenantId == p.TenantId && c.ExternalUserId == p.ExternalUserId;

    private static Expression<Func<Mensagem, bool>> DaPessoa(Pessoa p) =>
        m => m.Conversa.Sistema == p.Sistema && m.Conversa.TenantId == p.TenantId && m.Conversa.ExternalUserId == p.ExternalUserId;

    internal static Evento Evento(long conversaId, long? mensagemId, string tipo, string autor, DateTimeOffset em, object? dados) => new()
    {
        ConversaId = conversaId,
        MensagemId = mensagemId,
        Tipo = tipo,
        Autor = autor,
        Em = em,
        Dados = dados is null ? null : System.Text.Json.JsonSerializer.Serialize(dados, DadosDoEvento),
    };

    /// <summary>Campos vazios ficam de fora dos dados do evento.</summary>
    private static readonly System.Text.Json.JsonSerializerOptions DadosDoEvento = new()
    {
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull,
    };

    /// <summary>Tira espaços das pontas, padroniza a quebra de linha e remove caracteres de controle (o banco não aceita o nulo).</summary>
    private static string Limpar(string? texto)
    {
        if (string.IsNullOrEmpty(texto)) return "";
        var limpo = new StringBuilder(texto.Length);
        foreach (var c in texto.Replace("\r\n", "\n").Replace('\r', '\n'))
        {
            if (c == '\n' || c == '\t' || !char.IsControl(c)) limpo.Append(c);
        }
        return limpo.ToString().Trim();
    }
}
