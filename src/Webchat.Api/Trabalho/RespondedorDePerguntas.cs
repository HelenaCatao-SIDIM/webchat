using System.Collections.Concurrent;
using System.Diagnostics;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Conversas;
using Webchat.Dados;
using Webchat.Dominio;
using Webchat.Ia;

namespace Webchat.Trabalho;

/// <summary>
/// Pega as perguntas pendentes no banco e chama a IA do sistema, com tempo limite e um número máximo de chamadas ao
/// mesmo tempo (ADR-006). Não tenta de novo sozinho (RN-IA-04). O log nunca leva o texto da conversa.
/// </summary>
public sealed class RespondedorDePerguntas(
    IServiceScopeFactory escopos,
    IOptions<TrabalhoOptions> trabalho,
    SinalDePerguntas sinal,
    TimeProvider relogio,
    ILogger<RespondedorDePerguntas> log) : BackgroundService
{
    private static readonly TimeSpan Volta = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan Folga = TimeSpan.FromSeconds(60);
    private readonly ConcurrentDictionary<long, Task> _emAndamento = new();

    protected override async Task ExecuteAsync(CancellationToken parar)
    {
        if (!trabalho.Value.Ativo) return;

        try
        {
            await RecuperarAoIniciarAsync(parar);
        }
        catch (Exception e) when (e is not OperationCanceledException)
        {
            log.LogError(e, "Falha ao recuperar as perguntas pendentes ao iniciar.");
        }

        using var vagas = new SemaphoreSlim(Math.Max(1, trabalho.Value.ChamadasSimultaneas));
        var ultimaVarredura = relogio.GetUtcNow();
        try
        {
            while (!parar.IsCancellationRequested)
            {
                await vagas.WaitAsync(parar);
                long? id;
                try
                {
                    if (relogio.GetUtcNow() - ultimaVarredura > Folga)
                    {
                        ultimaVarredura = relogio.GetUtcNow();
                        await FalharPresasAsync(parar);
                    }
                    id = await ReservarAsync(parar);
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    vagas.Release();
                    log.LogError(e, "Falha ao buscar perguntas pendentes.");
                    await Task.Delay(Volta, relogio, parar);
                    continue;
                }

                if (id is null)
                {
                    vagas.Release();
                    await sinal.EsperarAsync(Volta, parar);
                    continue;
                }

                var perguntaId = id.Value;
                _emAndamento[perguntaId] = Task.Run(async () =>
                {
                    try
                    {
                        await ResponderAsync(perguntaId, parar);
                    }
                    finally
                    {
                        _emAndamento.TryRemove(perguntaId, out _);
                        vagas.Release();
                    }
                }, CancellationToken.None);
            }
        }
        catch (OperationCanceledException) when (parar.IsCancellationRequested)
        {
        }
        finally
        {
            await Task.WhenAll(_emAndamento.Values);
        }
    }

    /// <summary>Ao iniciar: pendente há mais que o tempo limite vira falha; as outras voltam para a fila.</summary>
    private async Task RecuperarAoIniciarAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
        var ias = escopo.ServiceProvider.GetRequiredService<CatalogoDeIas>();
        var agora = relogio.GetUtcNow();

        var pendentes = await db.Mensagens.Include(m => m.Conversa)
            .Where(m => m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente)
            .ToListAsync(ct);

        var falharam = 0;
        foreach (var pergunta in pendentes)
        {
            var desde = pergunta.PendenteDesde ?? pergunta.EnviadaEm;
            if (agora - desde > ias.TempoLimite(pergunta.Conversa.Sistema))
            {
                Falhar(db, pergunta, agora, MotivosDeFalha.Reinicio, null);
                falharam++;
            }
            else
            {
                pergunta.ProcessandoDesde = null;
            }
        }

        await db.SaveChangesAsync(ct);
        if (pendentes.Count > 0)
            log.LogInformation("Ao iniciar: {Retomadas} perguntas retomadas e {Falharam} marcadas como falha.", pendentes.Count - falharam, falharam);
    }

    /// <summary>Segurança: pergunta em processamento muito além do tempo limite (o processo caiu no meio) vira falha.</summary>
    private async Task FalharPresasAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
        var ias = escopo.ServiceProvider.GetRequiredService<CatalogoDeIas>();
        var agora = relogio.GetUtcNow();

        var emProcessamento = await db.Mensagens.Include(m => m.Conversa)
            .Where(m => m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente && m.ProcessandoDesde != null)
            .ToListAsync(ct);
        var presas = emProcessamento
            .Where(m => !_emAndamento.ContainsKey(m.Id) && agora - m.ProcessandoDesde!.Value > ias.TempoLimite(m.Conversa.Sistema) + Folga)
            .ToList();
        foreach (var pergunta in presas) Falhar(db, pergunta, agora, MotivosDeFalha.SemResposta, null);
        if (presas.Count > 0)
        {
            await db.SaveChangesAsync(ct);
            log.LogWarning("{Quantidade} perguntas presas marcadas como falha.", presas.Count);
        }
    }

    /// <summary>Reserva a pergunta pendente mais antiga, uma de cada vez por linha (FOR UPDATE SKIP LOCKED).</summary>
    private async Task<long?> ReservarAsync(CancellationToken ct)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
        var agora = relogio.GetUtcNow();

        var reservadas = await db.Database.SqlQuery<long>($"""
            UPDATE mensagens SET processando_desde = {agora}, tentativas = tentativas + 1
            WHERE id = (
                SELECT id FROM mensagens
                WHERE situacao_da_pergunta = 'pendente' AND processando_desde IS NULL
                ORDER BY pendente_desde, id
                LIMIT 1
                FOR UPDATE SKIP LOCKED)
            RETURNING id AS "Value"
            """).ToListAsync(ct);
        return reservadas.Count == 0 ? null : reservadas[0];
    }

    private async Task ResponderAsync(long perguntaId, CancellationToken parar)
    {
        await using var escopo = escopos.CreateAsyncScope();
        var db = escopo.ServiceProvider.GetRequiredService<WebchatDbContext>();
        var ias = escopo.ServiceProvider.GetRequiredService<CatalogoDeIas>();
        var chat = escopo.ServiceProvider.GetRequiredService<IOptionsSnapshot<ChatOptions>>().Value;

        Mensagem? pergunta = null;
        var cronometro = Stopwatch.StartNew();
        try
        {
            pergunta = await db.Mensagens.Include(m => m.Conversa).SingleOrDefaultAsync(m => m.Id == perguntaId, parar);
            if (pergunta is null || pergunta.SituacaoDaPergunta != SituacoesDaPergunta.Pendente) return;
            var conversa = pergunta.Conversa;

            if (!ias.TemIa(conversa.Sistema))
            {
                Falhar(db, pergunta, relogio.GetUtcNow(), MotivosDeFalha.SemIa, null);
                await db.SaveChangesAsync(CancellationToken.None);
                log.LogWarning("Pergunta {Pergunta} falhou: sistema {Sistema} sem IA configurada.", perguntaId, conversa.Sistema);
                return;
            }

            var paraIa = await MontarPerguntaAsync(db, pergunta, chat.MensagensDeHistorico, parar);

            string json;
            using (var tempo = CancellationTokenSource.CreateLinkedTokenSource(parar))
            {
                tempo.CancelAfter(ias.TempoLimite(conversa.Sistema));
                try
                {
                    json = await ias.Cliente(conversa.Sistema).PerguntarAsync(paraIa, tempo.Token);
                }
                catch (OperationCanceledException) when (!parar.IsCancellationRequested)
                {
                    await FalharAsync(db, pergunta, MotivosDeFalha.TempoLimite, cronometro);
                    return;
                }
                catch (FalhaDaIa e)
                {
                    await FalharAsync(db, pergunta, e.Motivo, cronometro, e.StatusHttp is null ? null : $"HTTP {e.StatusHttp}", e.StatusHttp);
                    return;
                }
                catch (Exception e) when (e is not OperationCanceledException)
                {
                    // Só o tipo da exceção: a mensagem de um erro da IA pode repetir o texto da pergunta.
                    await FalharAsync(db, pergunta, MotivosDeFalha.Erro, cronometro, e.GetType().Name);
                    return;
                }
            }

            RespostaDaIa resposta;
            try
            {
                resposta = RespostaDaIa.Ler(json);
            }
            catch (RespostaInvalida)
            {
                await FalharAsync(db, pergunta, MotivosDeFalha.RespostaInvalida, cronometro);
                return;
            }

            await GravarRespostaAsync(db, pergunta, resposta, json, (int)cronometro.ElapsedMilliseconds, chat.Textos.Encaminhamentos);
            if (resposta.TextoDescartado)
                log.LogWarning("Pergunta {Pergunta}: o texto da IA citava WhatsApp ou telefone e foi trocado pelo encaminhamento.", perguntaId);
            log.LogInformation(
                "Pergunta {Pergunta} respondida em {DuracaoMs} ms ({Sistema}, {Tamanho} caracteres, precisa de pessoa: {PrecisaDePessoa}).",
                perguntaId, cronometro.ElapsedMilliseconds, conversa.Sistema, resposta.Texto.Length, resposta.PrecisaDePessoa);
        }
        catch (OperationCanceledException) when (parar.IsCancellationRequested)
        {
            // O serviço está parando: a pergunta volta para a fila e é retomada ao iniciar.
            if (pergunta is not null)
            {
                await db.Mensagens.Where(m => m.Id == perguntaId && m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente)
                    .ExecuteUpdateAsync(s => s.SetProperty(m => m.ProcessandoDesde, (DateTimeOffset?)null), CancellationToken.None);
            }
        }
        catch (Exception e)
        {
            // Falha do próprio webchat (banco, por exemplo). Só o tipo da exceção vai para o log.
            log.LogError("Erro ao responder a pergunta {Pergunta}: {Erro}.", perguntaId, e.GetType().Name);
            if (pergunta is not null)
            {
                try
                {
                    db.ChangeTracker.Clear();
                    var recarregada = await db.Mensagens.SingleAsync(m => m.Id == perguntaId, CancellationToken.None);
                    if (recarregada.SituacaoDaPergunta == SituacoesDaPergunta.Pendente)
                        await FalharAsync(db, recarregada, MotivosDeFalha.Erro, cronometro);
                }
                catch (Exception gravar)
                {
                    log.LogError("Não foi possível marcar a pergunta {Pergunta} como falha: {Erro}.", perguntaId, gravar.GetType().Name);
                }
            }
        }
    }

    /// <summary>RN-IA-02: a pergunta, as últimas perguntas e respostas da conversa e o contexto. Nada que identifique a pessoa.</summary>
    private static async Task<PerguntaParaIa> MontarPerguntaAsync(WebchatDbContext db, Mensagem pergunta, int quantas, CancellationToken ct)
    {
        var anteriores = await db.Mensagens.AsNoTracking()
            .Where(m => m.ConversaId == pergunta.ConversaId && m.Id < pergunta.Id
                && ((m.Tipo == TiposDeMensagem.Pergunta && m.SituacaoDaPergunta == SituacoesDaPergunta.Respondida)
                    || m.Tipo == TiposDeMensagem.Resposta))
            .OrderByDescending(m => m.Id)
            .Take(Math.Max(0, quantas))
            .ToListAsync(ct);
        anteriores.Reverse();

        var historico = anteriores
            .Select(m => new MensagemDoHistorico(
                m.Tipo == TiposDeMensagem.Pergunta ? MensagemDoHistorico.Pessoa : MensagemDoHistorico.Ia, m.Texto))
            .ToList();
        var conversa = pergunta.Conversa;
        return new PerguntaParaIa(pergunta.Texto, historico,
            new ContextoDaPergunta(conversa.Sistema, conversa.AreaDaTela, conversa.TextoDoErro));
    }

    /// <summary>
    /// RN-IA-03 e RN-CV-08: grava o texto da IA (se houver) e, quando precisa de pessoa, o encaminhamento do webchat.
    /// Resposta sem texto e sem a marca também encaminha: a pessoa nunca fica sem resposta.
    /// </summary>
    private async Task GravarRespostaAsync(
        WebchatDbContext db, Mensagem pergunta, RespostaDaIa resposta, string json, int duracaoMs, EncaminhamentosOptions encaminhamentos)
    {
        var agora = relogio.GetUtcNow();
        var conversa = pergunta.Conversa;
        var precisa = resposta.PrecisaDePessoa || resposta.Texto.Length == 0;
        var motivo = resposta.PrecisaDePessoa ? resposta.MotivoEncaminhamento : "resposta_vazia";

        await using var transacao = await db.Database.BeginTransactionAsync(CancellationToken.None);
        var marcadas = await db.Mensagens
            .Where(m => m.Id == pergunta.Id && m.SituacaoDaPergunta == SituacoesDaPergunta.Pendente)
            .ExecuteUpdateAsync(s => s
                .SetProperty(m => m.SituacaoDaPergunta, SituacoesDaPergunta.Respondida)
                .SetProperty(m => m.ProcessandoDesde, (DateTimeOffset?)null), CancellationToken.None);
        if (marcadas == 0) return;

        Mensagem? textoDaIa = null;
        if (resposta.Texto.Length > 0)
        {
            textoDaIa = new Mensagem
            {
                ConversaId = conversa.Id,
                Remetente = Remetentes.Sidinho,
                Tipo = TiposDeMensagem.Resposta,
                Texto = resposta.Texto,
                EnviadaEm = agora,
                PerguntaId = pergunta.Id,
                ResultadoIa = json,
                DuracaoMs = duracaoMs,
            };
            db.Mensagens.Add(textoDaIa);
        }

        Mensagem? encaminhou = null;
        if (precisa)
        {
            encaminhou = new Mensagem
            {
                ConversaId = conversa.Id,
                Remetente = Remetentes.Sidinho,
                Tipo = TiposDeMensagem.Encaminhamento,
                // RN-CV-08: o texto pelo motivo; depois de uma orientação da IA, o complemento (ADR-011).
                Texto = Encaminhamento.Texto(encaminhamentos, motivo, depoisDeOrientacao: textoDaIa is not null),
                EnviadaEm = agora,
                PerguntaId = pergunta.Id,
                // Sem texto da IA, o resultado dela fica com o encaminhamento, para a administração mostrar o caminho.
                ResultadoIa = textoDaIa is null ? json : null,
                DuracaoMs = textoDaIa is null ? duracaoMs : null,
            };
            db.Mensagens.Add(encaminhou);
            conversa.PrecisouDePessoa = true;
        }

        conversa.UltimaMensagemEm = agora;
        await db.SaveChangesAsync(CancellationToken.None);

        db.Eventos.Add(ServicoDeConversas.Evento(conversa.Id, (textoDaIa ?? encaminhou)!.Id, TiposDeEvento.IaRespondeu, Autores.Sidinho, agora, new
        {
            pergunta_id = pergunta.Id,
            duracao_ms = duracaoMs,
            tamanho = resposta.Texto.Length,
            classificacao = resposta.Classificacao,
            confianca = resposta.Confianca,
            precisa_de_pessoa = precisa,
            texto_descartado = resposta.TextoDescartado ? true : (bool?)null,
        }));
        if (precisa)
        {
            db.Eventos.Add(ServicoDeConversas.Evento(conversa.Id, encaminhou!.Id, TiposDeEvento.PrecisaDePessoa, Autores.Sidinho, agora, new
            {
                pergunta_id = pergunta.Id,
                motivo,
            }));
        }

        await db.SaveChangesAsync(CancellationToken.None);
        await transacao.CommitAsync(CancellationToken.None);
    }

    private async Task FalharAsync(WebchatDbContext db, Mensagem pergunta, string motivo, Stopwatch cronometro, string? erro = null, int? statusHttp = null)
    {
        Falhar(db, pergunta, relogio.GetUtcNow(), motivo, (int)cronometro.ElapsedMilliseconds, statusHttp);
        await db.SaveChangesAsync(CancellationToken.None);
        log.LogWarning("Pergunta {Pergunta} falhou em {DuracaoMs} ms: {Motivo} {Erro}.",
            pergunta.Id, cronometro.ElapsedMilliseconds, motivo, erro ?? "");
    }

    /// <summary>RN-CV-09: a pergunta fica como falha e a janela mostra "Tentar de novo".</summary>
    private static void Falhar(WebchatDbContext db, Mensagem pergunta, DateTimeOffset agora, string motivo, int? duracaoMs, int? statusHttp = null)
    {
        pergunta.SituacaoDaPergunta = SituacoesDaPergunta.Falhou;
        pergunta.ProcessandoDesde = null;
        db.Eventos.Add(ServicoDeConversas.Evento(pergunta.ConversaId, pergunta.Id, TiposDeEvento.IaFalhou, Autores.Sistema, agora,
            new { motivo, duracao_ms = duracaoMs, status_http = statusHttp }));
    }
}
