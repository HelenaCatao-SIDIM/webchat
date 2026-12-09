using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Webchat.Ia;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>M2: o webchat chama a IA de verdade por HTTP, no contrato do ADR-007 (RN-IA-01 a RN-IA-05, RN-CV-08, RN-CV-09).</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class SerpiaTests(BancoDeTeste banco)
{
    private const string Encaminhamento = "Não consegui resolver isso por aqui. Fale com o nosso suporte pelo atendimento, no balão do canto da tela.";

    private static string ResultadoCompleto(string texto, bool precisaDePessoa = false, string? motivo = null) => JsonSerializer.Serialize(new
    {
        resposta = new
        {
            respostaFuncional = texto,
            classificacao = "RegraConfirmada",
            confianca = "alta",
            resumoProblema = "Como emitir a nota.",
            regrasIdentificadas = new[] { "Nota só sai com o certificado anexado." },
            evidencias = new[] { new { arquivo = "Notas/NotaService.cs", linhas = "10-20", metodo = "Emitir", trecho = "if (...)", explicacao = "Confere o certificado.", tipo = "RegraNegocio" } },
            necessitaIntervencaoHumana = precisaDePessoa,
            motivoEncaminhamento = motivo,
        },
        passos = new[] { new { iteracao = 1, ferramenta = "buscar_texto", argumentos = "{}", resumo = "Busca.", duracaoMs = 12, caracteresResultado = 300, erro = false } },
        metricas = new { iteracoes = 2, ferramentasExecutadas = 3, tokensEntrada = 1000, tokensSaida = 200, tokensTotais = 1200, duracaoMs = 8000, custoEstimadoUsd = 0.01m },
        avisos = Array.Empty<string>(),
        revisao = "e4938c5",
    });

    [Fact]
    public async Task Pergunta_vai_por_HTTP_com_a_credencial_e_o_resultado_inteiro_fica_guardado()
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto("Em Notas > Emitir, escolha a empresa e clique em Emitir.")));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var sufixo = Guid.NewGuid().ToString("N")[..8];
        var janela = app.Janela(tenant: "cliente-secreto-" + sufixo, pessoa: "pessoa-secreta-" + sufixo);

        var estado = await janela.PerguntarEEsperarAsync("Como emito uma nota?");

        var resposta = estado.Conversa!.Mensagens.Last();
        Assert.Equal("resposta", resposta.Tipo);
        Assert.Equal("Em Notas > Emitir, escolha a empresa e clique em Emitir.", resposta.Texto);

        var pedido = Assert.Single(serpia.Recebidos);
        Assert.Equal("/api/chat", pedido.Caminho);
        Assert.Equal("Bearer " + SerpiaFalsa.Credencial, pedido.Autorizacao);
        Assert.StartsWith("application/json", pedido.TipoDoConteudo);
        using (var corpo = JsonDocument.Parse(pedido.Corpo))
        {
            Assert.Equal("Como emito uma nota?", corpo.RootElement.GetProperty("pergunta").GetString());
            Assert.Equal(0, corpo.RootElement.GetProperty("historico").GetArrayLength());
            Assert.Equal("""{"sistema":"serp"}""", corpo.RootElement.GetProperty("contexto").GetRawText());
            Assert.Equal(["pergunta", "historico", "contexto"], corpo.RootElement.EnumerateObject().Select(p => p.Name));
        }
        Assert.DoesNotContain("cliente-secreto", pedido.Corpo);
        Assert.DoesNotContain("pessoa-secreta", pedido.Corpo);
        Assert.DoesNotContain("eyJ", pedido.Autorizacao + pedido.Corpo); // nenhum passe

        // RN-IA-03: o caminho inteiro fica guardado com a resposta.
        var guardado = await banco.ValorAsync<string>("SELECT resultado_ia::text FROM mensagens WHERE id = $1", resposta.Id);
        using var resultado = JsonDocument.Parse(guardado!);
        var raiz = resultado.RootElement;
        Assert.Equal("RegraConfirmada", raiz.GetProperty("resposta").GetProperty("classificacao").GetString());
        Assert.Equal("alta", raiz.GetProperty("resposta").GetProperty("confianca").GetString());
        Assert.Equal(1, raiz.GetProperty("resposta").GetProperty("evidencias").GetArrayLength());
        Assert.Equal(1, raiz.GetProperty("passos").GetArrayLength());
        Assert.Equal(1200, raiz.GetProperty("metricas").GetProperty("tokensTotais").GetInt32());
        Assert.Equal("RegraConfirmada", await banco.ValorAsync<string>(
            "SELECT dados->>'classificacao' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_respondeu'", resposta.Id));
    }

    [Fact]
    public async Task Segunda_pergunta_leva_o_historico_no_contrato()
    {
        var vez = 0;
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto($"Resposta {Interlocked.Increment(ref vez)}")));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        await janela.PerguntarEEsperarAsync("Primeira");
        await janela.PerguntarEEsperarAsync("Segunda");

        using var corpo = JsonDocument.Parse(serpia.Recebidos.Last().Corpo);
        Assert.Equal("""[{"papel":"user","conteudo":"Primeira"},{"papel":"assistant","conteudo":"Resposta 1"}]""",
            corpo.RootElement.GetProperty("historico").GetRawText());
    }

    [Theory]
    [InlineData("xingamento")]
    [InlineData("pedido_de_suporte")]
    public async Task Encaminhamento_do_SERPIA_mostra_so_o_texto_do_webchat_com_o_motivo(string motivo)
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto("", precisaDePessoa: true, motivo)));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Quero falar com um atendente");

        var mensagens = estado.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "encaminhamento"], mensagens.Select(m => m.Tipo));
        Assert.Equal(Encaminhamento, mensagens[2].Texto);
        Assert.Equal(motivo, await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'precisa_de_pessoa'", mensagens[2].Id));
        Assert.True(await banco.ValorAsync<bool>("SELECT precisou_de_pessoa FROM conversas WHERE protocolo = $1", estado.Conversa.Protocolo));
    }

    [Theory]
    [InlineData("Fale com a nossa equipe de suporte pelo WhatsApp +55 (31) 9761-6899.")]
    [InlineData("Anexe o certificado em Configurações > Empresas. Depois, chame o suporte no whatsapp.")]
    [InlineData("Ligue para (31) 3333-4444.")]
    public async Task Texto_da_IA_que_cita_WhatsApp_ou_telefone_nao_aparece(string texto)
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto(texto, precisaDePessoa: false)));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Como libero o certificado?");

        var mensagens = estado.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "encaminhamento"], mensagens.Select(m => m.Tipo));
        Assert.Equal(Encaminhamento, mensagens[2].Texto);
        Assert.Equal("contato_externo", await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'precisa_de_pessoa'", mensagens[2].Id));
        Assert.Equal("true", await banco.ValorAsync<string>(
            "SELECT dados->>'texto_descartado' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_respondeu'", mensagens[2].Id));
        // O resultado como veio continua guardado para a administração.
        Assert.Contains("respostaFuncional", await banco.ValorAsync<string>("SELECT resultado_ia::text FROM mensagens WHERE id = $1", mensagens[2].Id));
    }

    [Theory]
    [InlineData(401, "credencial_recusada")]
    [InlineData(403, "credencial_recusada")]
    [InlineData(500, "erro")]
    [InlineData(502, "erro")]
    public async Task Erro_HTTP_da_IA_vira_falha_com_tentar_de_novo(int status, string motivo)
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (status, """{"title":"falhou"}"""));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Pergunta");

        var pergunta = estado.Conversa!.Mensagens.Last();
        Assert.Equal("falhou", pergunta.Situacao);
        Assert.True(pergunta.PodeTentarDeNovo);
        Assert.Equal(motivo, await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_falhou'", pergunta.Id));
        Assert.Equal(status.ToString(), await banco.ValorAsync<string>(
            "SELECT dados->>'status_http' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_falhou'", pergunta.Id));
    }

    [Fact]
    public async Task SERPIA_desligado_vira_falha_e_tentar_de_novo_responde_quando_ele_volta()
    {
        var porta = SerpiaFalsa.PortaLivre();
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes($"http://127.0.0.1:{porta}/api/chat"));
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Como emito uma nota?");

        var pergunta = estado.Conversa!.Mensagens.Last();
        Assert.Equal("falhou", pergunta.Situacao);
        Assert.True(pergunta.PodeTentarDeNovo);
        Assert.Equal("Não consegui responder agora. Tente de novo em alguns minutos.", estado.Textos.Falha);
        Assert.Equal("fora_do_ar", await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_falhou'", pergunta.Id));

        // O SERPIA volta e a pessoa toca em "Tentar de novo".
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto("Agora respondi.")), porta);
        var reenviada = await ClienteDaJanela.Ler(await janela.TentarDeNovoAsync(pergunta.Id), HttpStatusCode.Accepted);
        var respondida = await janela.EsperarRespostaAsync(reenviada);

        Assert.Equal("Agora respondi.", respondida.Conversa!.Mensagens.Last().Texto);
        Assert.Equal("Como emito uma nota?", JsonDocument.Parse(Assert.Single(serpia.Recebidos).Corpo).RootElement.GetProperty("pergunta").GetString());
    }

    [Fact]
    public async Task Resposta_fora_do_contrato_vira_falha()
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, "<html>não é o SERPIA</html>"));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync("Pergunta");

        Assert.Equal("resposta_invalida", await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_falhou'", estado.Conversa!.Mensagens.Last().Id));
    }

    [Fact]
    public async Task Log_da_chamada_HTTP_nao_leva_o_texto_nem_a_credencial()
    {
        await using var serpia = await SerpiaFalsa.IniciarAsync(_ => (200, ResultadoCompleto("Texto-da-resposta-secreta")));
        await using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(serpia.Endereco));
        var janela = app.Janela();

        await janela.PerguntarEEsperarAsync("Texto-da-pergunta-secreta");

        var log = string.Join('\n', app.Log);
        Assert.Contains("respondida", log);
        Assert.DoesNotContain("Texto-da-pergunta-secreta", log);
        Assert.DoesNotContain("Texto-da-resposta-secreta", log);
        Assert.DoesNotContain(SerpiaFalsa.Credencial, log);
    }

    [Theory]
    [InlineData(null, "http://127.0.0.1:5080/api/chat", "Credencial")]
    [InlineData("credencial", "nao-e-endereco", "Endereco")]
    [InlineData("credencial", "ftp://127.0.0.1/api/chat", "Endereco")]
    public void IA_de_verdade_sem_endereco_ou_credencial_impede_o_inicio(string? credencial, string endereco, string campo)
    {
        using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(endereco, credencial));

        var erro = Assert.ThrowsAny<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("Ias:serp:" + campo, erro.Message);
    }

    [Theory]
    [InlineData("http://serpia.sidim.com.br/api/chat", "credencial-de-producao-com-mais-de-32-caracteres", "https")]
    [InlineData("https://serpia.sidim.com.br/api/chat", "curta", "32 caracteres")]
    public void Em_producao_a_IA_exige_https_e_credencial_longa(string endereco, string credencial, string trecho)
    {
        using var app = new FabricaDoWebchat(banco, SerpiaFalsa.Ajustes(endereco, credencial), ambiente: "Production");

        var erro = Assert.ThrowsAny<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains(trecho, erro.Message);
    }

    [Fact]
    public void Em_producao_a_IA_simulada_impede_o_inicio()
    {
        using var app = new FabricaDoWebchat(banco, ambiente: "Production");

        var erro = Assert.ThrowsAny<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("simulada", erro.Message);
    }

    [Theory]
    [InlineData("Fale conosco pelo WhatsApp.", true)]
    [InlineData("Chame no Whats App da equipe.", true)]
    [InlineData("Acesse wa.me/553197616899", true)]
    [InlineData("Ligue para +55 (31) 9761-6899.", true)]
    [InlineData("Telefone (31) 99761-6899", true)]
    [InlineData("O número 553197616899 é o do suporte.", true)]
    [InlineData("Preencha o campo Telefone do fornecedor em Cadastros > Pessoas.", false)]
    [InlineData("O CNPJ 12.345.678/0001-90 aparece na nota 2024-1234.", false)]
    [InlineData("O empenho 1234-5678 foi anulado em 10/12/2026.", false)]
    public void Reconhece_contato_externo_sem_pegar_texto_comum(string texto, bool cita)
    {
        Assert.Equal(cita, RespostaDaIa.CitaContatoExterno(texto));
    }
}
