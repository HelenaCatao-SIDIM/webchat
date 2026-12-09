using System.Net;
using Microsoft.Extensions.DependencyInjection;
using Webchat.Conversas;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>Especificação 5: perguntar, receber, avaliar, limites, nova conversa e isolamento.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class ConversaTests(BancoDeTeste banco)
{
    [Fact]
    public async Task Sem_conversa_aberta_a_janela_mostra_a_saudacao_e_nada_e_gravado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.EstadoAsync();

        Assert.Null(estado.Conversa);
        Assert.Equal(app.Textos.Saudacao.Replace("{sistema}", "SERP"), estado.Saudacao);
        Assert.Contains("SERP", estado.Saudacao);
        Assert.Equal(1000, estado.TamanhoMaximoMensagem);
        Assert.Equal(20, estado.SegundosParaAvisoDeDemora);
        Assert.Equal(0, await banco.ValorAsync<long>(
            "SELECT count(*) FROM conversas WHERE tenant_id = $1 AND external_user_id = $2", janela.Tenant, janela.Pessoa));
    }

    [Fact]
    public async Task Pergunta_fica_pendente_e_a_resposta_chega_com_isso_ajudou()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var enviado = await ClienteDaJanela.Ler(await janela.PerguntarAsync("Como emito a nota?"), HttpStatusCode.Accepted);

        var conversa = enviado.Conversa!;
        Assert.StartsWith("CH-", conversa.Protocolo);
        Assert.Equal(["saudacao", "pergunta"], conversa.Mensagens.Select(m => m.Tipo));
        Assert.Equal(app.Textos.Saudacao.Replace("{sistema}", "SERP"), conversa.Mensagens[0].Texto);
        Assert.Equal("Como emito a nota?", conversa.Mensagens[1].Texto);

        var respondido = await janela.EsperarRespostaAsync(enviado);
        var mensagens = respondido.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "resposta"], mensagens.Select(m => m.Tipo));
        Assert.Equal("respondida", mensagens[1].Situacao);
        Assert.True(mensagens[2].Avaliavel);
        Assert.Null(mensagens[2].Avaliacao);
        Assert.False(mensagens[0].Avaliavel);

        Assert.Equal(["aberta", "pergunta_enviada", "ia_respondeu"], await banco.TiposDeEventoAsync(conversa.Protocolo));
    }

    [Fact]
    public async Task Fechar_e_abrir_de_novo_retoma_a_mesma_conversa()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var primeira = await janela.PerguntarEEsperarAsync("Primeira pergunta");

        var reaberta = await janela.EstadoAsync();

        Assert.Equal(primeira.Conversa!.Protocolo, reaberta.Conversa!.Protocolo);
        Assert.Equal(primeira.Conversa.Mensagens.Select(m => m.Id), reaberta.Conversa.Mensagens.Select(m => m.Id));
    }

    [Fact]
    public async Task O_mesmo_envio_repetido_nao_vira_duas_perguntas()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();
        var chave = Guid.NewGuid();

        await ClienteDaJanela.Ler(await janela.PerguntarAsync("Repetida", chave), HttpStatusCode.Accepted);
        var segunda = await ClienteDaJanela.Ler(await janela.PerguntarAsync("Repetida", chave), HttpStatusCode.Accepted);

        Assert.Single(segunda.Conversa!.Mensagens, m => m.Tipo == "pergunta");
    }

    [Fact]
    public async Task Uma_pergunta_por_vez()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();
        await ClienteDaJanela.Ler(await janela.PerguntarAsync("Primeira"), HttpStatusCode.Accepted);

        var problema = await ClienteDaJanela.Problema(await janela.PerguntarAsync("Segunda"), HttpStatusCode.Conflict);

        Assert.Equal("pergunta_pendente", problema.Codigo);
        Assert.Equal(app.Textos.PerguntaPendente, problema.Detail);
    }

    [Fact]
    public async Task Mensagem_acima_do_limite_e_recusada_com_o_texto_certo()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var problema = await ClienteDaJanela.Problema(await janela.PerguntarAsync(new string('a', 1001)), HttpStatusCode.BadRequest);

        Assert.Equal("mensagem_grande", problema.Codigo);
        Assert.Equal(app.Textos.MensagemGrande.Replace("{limite}", "1.000"), problema.Detail);
        Assert.Contains("1.000", problema.Detail);
        await ClienteDaJanela.Ler(await janela.PerguntarAsync(new string('a', 1000)), HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Mensagem_vazia_e_recusada()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var problema = await ClienteDaJanela.Problema(await janela.PerguntarAsync(" \n\t "), HttpStatusCode.BadRequest);

        Assert.Equal("texto_vazio", problema.Codigo);
        Assert.Equal(app.Textos.MensagemVazia, problema.Detail);
    }

    [Fact]
    public async Task Perguntas_demais_na_hora_sao_recusadas()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:PerguntasPorHora"] = "2" });
        var janela = app.Janela();
        await janela.PerguntarEEsperarAsync("Uma");
        await janela.PerguntarEEsperarAsync("Duas");

        var problema = await ClienteDaJanela.Problema(await janela.PerguntarAsync("Três"), HttpStatusCode.TooManyRequests);

        Assert.Equal("muitas_perguntas", problema.Codigo);
        Assert.Equal(app.Textos.MuitasPerguntas, problema.Detail);

        // O limite é por pessoa: outra pessoa pergunta normalmente.
        await ClienteDaJanela.Ler(await app.Janela(tenant: janela.Tenant).PerguntarAsync("Outra pessoa"), HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Texto_e_guardado_como_veio_sem_caracteres_de_controle()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await ClienteDaJanela.Ler(
            await janela.PerguntarAsync("  <b>negrito</b>\r\nlinha\u0000 dois  "), HttpStatusCode.Accepted);

        Assert.Equal("<b>negrito</b>\nlinha dois", estado.Conversa!.Mensagens.Single(m => m.Tipo == "pergunta").Texto);
    }

    [Fact]
    public async Task Avaliacao_vale_uma_vez_por_resposta()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var estado = await janela.PerguntarEEsperarAsync("Pergunta para avaliar");
        var resposta = estado.Conversa!.Mensagens.Single(m => m.Tipo == "resposta");

        var avaliado = await ClienteDaJanela.Ler(await janela.AvaliarAsync(resposta.Id, "ajudou"), HttpStatusCode.OK);
        Assert.Equal("ajudou", avaliado.Conversa!.Mensagens.Single(m => m.Id == resposta.Id).Avaliacao);

        // Repetir a mesma avaliação não muda nada; trocar é recusado.
        await ClienteDaJanela.Ler(await janela.AvaliarAsync(resposta.Id, "ajudou"), HttpStatusCode.OK);
        var trocar = await ClienteDaJanela.Problema(await janela.AvaliarAsync(resposta.Id, "nao_ajudou"), HttpStatusCode.Conflict);
        Assert.Equal("ja_avaliada", trocar.Codigo);

        var invalida = await ClienteDaJanela.Problema(await janela.AvaliarAsync(resposta.Id, "talvez"), HttpStatusCode.BadRequest);
        Assert.Equal("avaliacao_invalida", invalida.Codigo);

        var eventos = await banco.TiposDeEventoAsync(estado.Conversa.Protocolo);
        Assert.Single(eventos, t => t == "avaliada");
    }

    [Fact]
    public async Task Saudacao_e_pergunta_nao_tem_avaliacao()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var estado = await janela.PerguntarEEsperarAsync("Pergunta");

        foreach (var m in estado.Conversa!.Mensagens.Where(m => m.Tipo != "resposta"))
        {
            var problema = await ClienteDaJanela.Problema(await janela.AvaliarAsync(m.Id, "ajudou"), HttpStatusCode.Conflict);
            Assert.Equal("nao_avaliavel", problema.Codigo);
        }
    }

    [Fact]
    public async Task Ninguem_ve_nem_mexe_na_conversa_de_outra_pessoa()
    {
        await using var app = new FabricaDoWebchat(banco);
        var ana = app.Janela();
        var colega = app.Janela(tenant: ana.Tenant);              // mesmo cliente, outra pessoa
        var outroCliente = app.Janela(pessoa: ana.Pessoa);         // mesma pessoa em outro cliente
        var estado = await ana.PerguntarEEsperarAsync("Pergunta da Ana");
        var resposta = estado.Conversa!.Mensagens.Single(m => m.Tipo == "resposta");
        var pergunta = estado.Conversa.Mensagens.Single(m => m.Tipo == "pergunta");

        foreach (var outro in new[] { colega, outroCliente })
        {
            Assert.Null((await outro.EstadoAsync()).Conversa);
            Assert.Equal("nao_encontrada", (await ClienteDaJanela.Problema(await outro.AvaliarAsync(resposta.Id, "nao_ajudou"), HttpStatusCode.NotFound)).Codigo);
            Assert.Equal("nao_encontrada", (await ClienteDaJanela.Problema(await outro.TentarDeNovoAsync(pergunta.Id), HttpStatusCode.NotFound)).Codigo);
        }

        Assert.Null((await ana.EstadoAsync()).Conversa!.Mensagens.Single(m => m.Id == resposta.Id).Avaliacao);
    }

    [Fact]
    public async Task Nova_conversa_encerra_a_atual()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var primeira = await janela.PerguntarEEsperarAsync("Primeira conversa");

        var depois = await ClienteDaJanela.Ler(await janela.NovaAsync(), HttpStatusCode.OK);

        Assert.Null(depois.Conversa);
        Assert.Equal("encerrada", await banco.ValorAsync<string>("SELECT situacao FROM conversas WHERE protocolo = $1", primeira.Conversa!.Protocolo));
        Assert.Equal("nova_conversa", await banco.ValorAsync<string>("SELECT desfecho FROM conversas WHERE protocolo = $1", primeira.Conversa.Protocolo));
        Assert.Equal("encerrada", (await banco.TiposDeEventoAsync(primeira.Conversa.Protocolo)).Last());

        var segunda = await janela.PerguntarEEsperarAsync("Segunda conversa");
        Assert.NotEqual(primeira.Conversa.Protocolo, segunda.Conversa!.Protocolo);
        Assert.Equal("saudacao", segunda.Conversa.Mensagens[0].Tipo);
    }

    [Fact]
    public async Task Nova_conversa_espera_a_resposta_pendente()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();
        await ClienteDaJanela.Ler(await janela.PerguntarAsync("Pendente"), HttpStatusCode.Accepted);

        var problema = await ClienteDaJanela.Problema(await janela.NovaAsync(), HttpStatusCode.Conflict);

        Assert.Equal("pergunta_pendente", problema.Codigo);
    }

    [Fact]
    public async Task Conversa_parada_alem_do_limite_e_encerrada_como_inativa()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var estado = await janela.PerguntarEEsperarAsync("Pergunta antiga");
        await banco.ExecutarAsync("UPDATE conversas SET ultima_mensagem_em = now() - interval '61 minutes' WHERE protocolo = $1",
            estado.Conversa!.Protocolo);

        var reaberta = await janela.EstadoAsync();

        Assert.Null(reaberta.Conversa);
        Assert.Equal("inativa", await banco.ValorAsync<string>("SELECT desfecho FROM conversas WHERE protocolo = $1", estado.Conversa.Protocolo));
        Assert.Equal("encerrada", (await banco.TiposDeEventoAsync(estado.Conversa.Protocolo)).Last());
    }

    [Fact]
    public async Task Rotina_do_trabalhador_encerra_as_inativas_de_todos()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var estado = await janela.PerguntarEEsperarAsync("Pergunta antiga");
        await banco.ExecutarAsync("UPDATE conversas SET ultima_mensagem_em = now() - interval '2 hours' WHERE protocolo = $1",
            estado.Conversa!.Protocolo);

        await using (var escopo = app.Services.CreateAsyncScope())
        {
            var servico = escopo.ServiceProvider.GetRequiredService<ServicoDeConversas>();
            Assert.True(await servico.EncerrarInativasAsync(null, CancellationToken.None) >= 1);
        }

        Assert.Equal("inativa", await banco.ValorAsync<string>("SELECT desfecho FROM conversas WHERE protocolo = $1", estado.Conversa.Protocolo));
    }

    [Fact]
    public async Task Conversa_com_pergunta_pendente_nao_e_encerrada_por_inatividade()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();
        var estado = await ClienteDaJanela.Ler(await janela.PerguntarAsync("Pendente"), HttpStatusCode.Accepted);
        await banco.ExecutarAsync("UPDATE conversas SET ultima_mensagem_em = now() - interval '2 hours' WHERE protocolo = $1",
            estado.Conversa!.Protocolo);

        var depois = await janela.EstadoAsync();

        Assert.Equal(estado.Conversa.Protocolo, depois.Conversa!.Protocolo);
    }
}
