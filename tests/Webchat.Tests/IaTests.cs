using System.Net;
using System.Text.Json;
using Webchat.Ia;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>Capítulo 6 e RN-CV-08/09: o trabalhador, o contrato com a IA, "precisa de pessoa" e falhas.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class IaTests(BancoDeTeste banco)
{
    private const string Encaminhamento = "Não consegui resolver isso por aqui. Fale com o nosso suporte pelo atendimento, no balão do canto da tela.";
    private const string Falha = "Não consegui responder agora. Tente de novo em alguns minutos.";

    [Fact]
    public async Task Precisa_de_pessoa_mostra_a_orientacao_e_depois_o_encaminhamento_sem_avaliacao()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Não consigo anexar o certificado [pessoa]");

        var mensagens = estado.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "resposta", "encaminhamento"], mensagens.Select(m => m.Tipo));
        Assert.StartsWith("Para anexar o certificado", mensagens[2].Texto);
        Assert.True(mensagens[2].Avaliavel);
        Assert.Equal(Encaminhamento, mensagens[3].Texto);
        Assert.Equal("sidinho", mensagens[3].Remetente);
        Assert.False(mensagens[3].Avaliavel);

        var protocolo = estado.Conversa.Protocolo;
        Assert.True(await banco.ValorAsync<bool>("SELECT precisou_de_pessoa FROM conversas WHERE protocolo = $1", protocolo));
        Assert.Equal(["aberta", "pergunta_enviada", "ia_respondeu", "precisa_de_pessoa"], await banco.TiposDeEventoAsync(protocolo));
        Assert.Equal("pedido_de_suporte", await banco.ValorAsync<string>(
            "SELECT e.dados->>'motivo' FROM eventos e JOIN conversas c ON c.id = e.conversa_id WHERE c.protocolo = $1 AND e.tipo = 'precisa_de_pessoa'", protocolo));

        // A pessoa continua podendo perguntar.
        await ClienteDaJanela.Ler(await janela.PerguntarAsync("Outra dúvida"), HttpStatusCode.Accepted);
    }

    [Fact]
    public async Task Precisa_de_pessoa_sem_orientacao_mostra_so_o_encaminhamento_e_guarda_o_caminho_nele()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Quero falar com alguém [pessoa-sem-texto]");

        var mensagens = estado.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "encaminhamento"], mensagens.Select(m => m.Tipo));
        Assert.False(mensagens[2].Avaliavel);
        var resultado = await banco.ValorAsync<string>("SELECT resultado_ia::text FROM mensagens WHERE id = $1", mensagens[2].Id);
        Assert.Contains("necessitaIntervencaoHumana", resultado);
    }

    [Fact]
    public async Task Resposta_vazia_sem_a_marca_tambem_encaminha()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Pergunta [vazia]");

        Assert.Equal("encaminhamento", estado.Conversa!.Mensagens.Last().Tipo);
        Assert.Equal("resposta_vazia", await banco.ValorAsync<string>(
            "SELECT e.dados->>'motivo' FROM eventos e JOIN conversas c ON c.id = e.conversa_id WHERE c.protocolo = $1 AND e.tipo = 'precisa_de_pessoa'",
            estado.Conversa.Protocolo));
    }

    [Theory]
    [InlineData("Pergunta [erro]", "erro")]
    [InlineData("Pergunta [invalida]", "resposta_invalida")]
    public async Task IA_com_erro_vira_falha_com_tentar_de_novo(string texto, string motivo)
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync(texto);

        var pergunta = estado.Conversa!.Mensagens.Last();
        Assert.Equal("pergunta", pergunta.Tipo);
        Assert.Equal("falhou", pergunta.Situacao);
        Assert.True(pergunta.PodeTentarDeNovo);
        Assert.Equal(Falha, estado.Textos.Falha);
        Assert.Equal(motivo, await banco.ValorAsync<string>(
            "SELECT e.dados->>'motivo' FROM eventos e WHERE e.mensagem_id = $1 AND e.tipo = 'ia_falhou'", pergunta.Id));
    }

    [Fact]
    public async Task IA_que_passa_do_tempo_limite_vira_falha()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Ias:serp:TempoLimiteSegundos"] = "1" });
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Pergunta [lenta:5]");

        var pergunta = estado.Conversa!.Mensagens.Last();
        Assert.Equal("falhou", pergunta.Situacao);
        Assert.Equal("tempo_limite", await banco.ValorAsync<string>(
            "SELECT e.dados->>'motivo' FROM eventos e WHERE e.mensagem_id = $1 AND e.tipo = 'ia_falhou'", pergunta.Id));
    }

    [Fact]
    public async Task Tentar_de_novo_reenvia_a_mesma_pergunta()
    {
        var ia = new IaDeTeste((_, chamada) => chamada == 1
            ? Task.FromException<string>(new HttpRequestException("fora do ar"))
            : Task.FromResult(IaDeTeste.Resposta("Agora deu certo.")));
        await using var app = new FabricaDoWebchat(banco, ia: ia);
        var janela = app.Janela();
        var falhou = await janela.PerguntarEEsperarAsync("Pergunta que falha uma vez");
        var pergunta = falhou.Conversa!.Mensagens.Last();
        Assert.True(pergunta.PodeTentarDeNovo);

        var reenviada = await ClienteDaJanela.Ler(await janela.TentarDeNovoAsync(pergunta.Id), HttpStatusCode.Accepted);
        Assert.Equal("pendente", reenviada.Conversa!.Mensagens.Single(m => m.Id == pergunta.Id).Situacao);
        var respondida = await janela.EsperarRespostaAsync(reenviada);

        Assert.Equal("Agora deu certo.", respondida.Conversa!.Mensagens.Last().Texto);
        Assert.Equal(2, ia.Recebidas.Count);
        Assert.All(ia.Recebidas, r => Assert.Equal("Pergunta que falha uma vez", r.Pergunta));
        Assert.Equal(["aberta", "pergunta_enviada", "ia_falhou", "pergunta_enviada", "ia_respondeu"],
            await banco.TiposDeEventoAsync(falhou.Conversa.Protocolo));
    }

    [Fact]
    public async Task So_a_ultima_pergunta_que_falhou_pode_ser_reenviada()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var estado = await janela.PerguntarEEsperarAsync("Primeira [erro]");
        var primeira = estado.Conversa!.Mensagens.Last();
        estado = await janela.PerguntarEEsperarAsync("Segunda, que dá certo");
        Assert.False(estado.Conversa!.Mensagens.Single(m => m.Id == primeira.Id).PodeTentarDeNovo);

        var problema = await ClienteDaJanela.Problema(await janela.TentarDeNovoAsync(primeira.Id), HttpStatusCode.Conflict);
        Assert.Equal("nao_pode_tentar", problema.Codigo);

        var respondida = estado.Conversa.Mensagens.Single(m => m.Tipo == "pergunta" && m.Situacao == "respondida");
        Assert.Equal(HttpStatusCode.Conflict, (await janela.TentarDeNovoAsync(respondida.Id)).StatusCode);
    }

    [Fact]
    public async Task A_IA_recebe_so_a_pergunta_o_historico_e_o_sistema()
    {
        var ia = new IaDeTeste((p, n) => Task.FromResult(n == 2
            ? IaDeTeste.Resposta("", precisaDePessoa: true, motivo: "baixa_confianca")
            : IaDeTeste.Resposta($"Resposta {n}")));
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:MensagensDeHistorico"] = "3" }, ia);
        var janela = app.Janela(tenant: "cliente-secreto-123", pessoa: "pessoa-secreta-456");

        await janela.PerguntarEEsperarAsync("P1");
        await janela.PerguntarEEsperarAsync("P2");
        await janela.PerguntarEEsperarAsync("P3");
        await janela.PerguntarEEsperarAsync("P4");

        var recebidas = ia.Recebidas.ToList();
        Assert.Empty(recebidas[0].Historico);
        // A saudação e o encaminhamento (textos do webchat) não vão; das perguntas e respostas, as últimas 3.
        Assert.Equal([("user", "P1"), ("assistant", "Resposta 1"), ("user", "P2")],
            recebidas[2].Historico.Select(h => (h.Papel, h.Conteudo)));
        Assert.Equal([("user", "P2"), ("user", "P3"), ("assistant", "Resposta 3")],
            recebidas[3].Historico.Select(h => (h.Papel, h.Conteudo)));
        Assert.All(recebidas, r => Assert.Equal("serp", r.Contexto.Sistema));

        var json = JsonSerializer.Serialize(recebidas);
        Assert.DoesNotContain("cliente-secreto-123", json);
        Assert.DoesNotContain("pessoa-secreta-456", json);
        Assert.DoesNotContain("eyJ", json); // nenhum passe
    }

    [Fact]
    public void Contrato_com_a_IA_tem_os_nomes_do_ADR_007()
    {
        var pergunta = new PerguntaParaIa("Como faço?", [new MensagemDoHistorico("user", "Oi")], new ContextoDaPergunta("serp"));

        var json = JsonSerializer.Serialize(pergunta);

        Assert.Equal("""{"pergunta":"Como faço?","historico":[{"papel":"user","conteudo":"Oi"}],"contexto":{"sistema":"serp"}}""",
            json.Replace("\\u00E7", "ç"));
    }

    [Fact]
    public void Leitura_da_resposta_no_formato_do_SERPIA()
    {
        var resposta = RespostaDaIa.Ler("""
            {"resposta":{"respostaFuncional":"  Texto  ","classificacao":"RegraConfirmada","confianca":"alta",
             "necessitaIntervencaoHumana":true,"motivoEncaminhamento":"juridico"},
             "passos":[],"metricas":{"duracaoMs":10},"avisos":[],"revisao":"abc"}
            """);

        Assert.Equal("Texto", resposta.Texto);
        Assert.True(resposta.PrecisaDePessoa);
        Assert.Equal("juridico", resposta.MotivoEncaminhamento);
        Assert.Equal("RegraConfirmada", resposta.Classificacao);
    }

    [Theory]
    [InlineData("não é json")]
    [InlineData("[]")]
    [InlineData("""{"resposta":"texto"}""")]
    [InlineData("""{"outra":1}""")]
    public void Resposta_fora_do_contrato_e_recusada(string json) =>
        Assert.Throws<RespostaInvalida>(() => RespostaDaIa.Ler(json));
}
