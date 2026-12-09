using System.Net;
using System.Text.Json;
using Microsoft.Extensions.Options;
using Webchat.Configuracao;
using Webchat.Conversas;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>RN-CV-08 e ADR-011: o texto do encaminhamento pelo motivo e o resumo para o suporte.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class EncaminhamentoTests(BancoDeTeste banco)
{
    private const string Numero = "553197616899";

    // ---------- Texto pelo motivo ----------

    [Theory]
    [InlineData("pedido_de_suporte", nameof(EncaminhamentosOptions.Atendente))]
    [InlineData("xingamento", nameof(EncaminhamentosOptions.Xingamento))]
    [InlineData("exaltacao", nameof(EncaminhamentosOptions.Irritacao))]
    [InlineData("repeticao", nameof(EncaminhamentosOptions.Repeticao))]
    [InlineData("andamento_de_demanda", nameof(EncaminhamentosOptions.Chamado))]
    [InlineData("juridico_comercial", nameof(EncaminhamentosOptions.JuridicoComercial))]
    [InlineData("baixa_confianca", nameof(EncaminhamentosOptions.Padrao))]
    [InlineData("indicado_na_analise", nameof(EncaminhamentosOptions.Padrao))]
    public async Task Cada_motivo_mostra_o_seu_texto(string motivo, string chave)
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync($"Uma dúvida [motivo:{motivo}]");

        var esperado = (string)typeof(EncaminhamentosOptions).GetProperty(chave)!.GetValue(app.Textos.Encaminhamentos)!;
        var mensagens = estado.Conversa!.Mensagens;
        Assert.Equal(["saudacao", "pergunta", "encaminhamento"], mensagens.Select(m => m.Tipo));
        Assert.Equal(esperado, mensagens[2].Texto);
        Assert.Equal(motivo, await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'precisa_de_pessoa'", mensagens[2].Id));
    }

    [Fact]
    public async Task Resposta_vazia_usa_o_texto_padrao()
    {
        await using var app = new FabricaDoWebchat(banco);

        var estado = await app.Janela().PerguntarEEsperarAsync("Uma dúvida [vazia]");

        Assert.Equal(app.Textos.Encaminhamentos.Padrao, estado.Conversa!.Mensagens.Last().Texto);
    }

    [Fact]
    public void Depois_de_uma_orientacao_vale_o_complemento_menos_nos_motivos_com_texto_proprio()
    {
        var textos = new EncaminhamentosOptions();

        Assert.Equal(textos.Complemento, Encaminhamento.Texto(textos, "certificado_digital", depoisDeOrientacao: true));
        Assert.Equal(textos.Complemento, Encaminhamento.Texto(textos, null, depoisDeOrientacao: true));
        Assert.Equal(textos.Padrao, Encaminhamento.Texto(textos, "certificado_digital", depoisDeOrientacao: false));
        Assert.Equal(textos.Padrao, Encaminhamento.Texto(textos, null, depoisDeOrientacao: false));
        Assert.Equal(textos.Atendente, Encaminhamento.Texto(textos, "pedido_de_suporte", depoisDeOrientacao: true));
        Assert.DoesNotContain("Não consegui resolver", textos.Complemento);
    }

    [Fact]
    public void Textos_configurados_nao_citam_WhatsApp_nem_telefone()
    {
        var todos = typeof(EncaminhamentosOptions).GetProperties().Select(p => (string)p.GetValue(new EncaminhamentosOptions())!)
            .Concat(typeof(TextosOptions).GetProperties().Where(p => p.PropertyType == typeof(string))
                .Select(p => (string)p.GetValue(new TextosOptions())!));

        Assert.All(todos, texto => Assert.False(Webchat.Ia.RespostaDaIa.CitaContatoExterno(texto), texto));
    }

    // ---------- Resumo para o suporte ----------

    [Fact]
    public async Task So_o_ultimo_encaminhamento_leva_o_resumo_com_as_perguntas_e_o_link_do_WhatsApp()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:WhatsAppDoSuporte"] = Numero });
        var janela = app.Janela();

        await janela.PerguntarEEsperarAsync("Como emito uma nota?");
        await janela.PerguntarEEsperarAsync("Quero falar com alguém [pessoa-sem-texto]");
        await janela.PerguntarEEsperarAsync("E o certificado,\n  como anexo? [pessoa]");
        var estado = await janela.PerguntarEEsperarAsync("Obrigado");

        var conversa = estado.Conversa!;
        var encaminhamentos = conversa.Mensagens.Where(m => m.Tipo == "encaminhamento").ToList();
        Assert.Equal(2, encaminhamentos.Count);
        Assert.Null(encaminhamentos[0].Suporte);
        Assert.All(conversa.Mensagens.Where(m => m.Tipo != "encaminhamento"), m => Assert.Null(m.Suporte));

        var suporte = encaminhamentos[1].Suporte!;
        Assert.Contains("Protocolo: " + conversa.Protocolo, suporte.Resumo);
        Assert.Contains("SERP", suporte.Resumo);
        // As perguntas até o encaminhamento, na ordem e numa linha cada; a de depois não entra.
        Assert.EndsWith(
            "- Como emito uma nota?\n- Quero falar com alguém [pessoa-sem-texto]\n- E o certificado, como anexo? [pessoa]",
            suporte.Resumo);
        Assert.DoesNotContain("Obrigado", suporte.Resumo);

        Assert.Equal($"https://wa.me/{Numero}?text={Uri.EscapeDataString(suporte.Resumo)}", suporte.LinkWhatsApp);
    }

    [Fact]
    public async Task Sem_numero_do_suporte_so_ha_o_resumo_para_copiar()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:WhatsAppDoSuporte"] = "" });

        var estado = await app.Janela().PerguntarEEsperarAsync("Quero falar com alguém [pessoa-sem-texto]");

        var suporte = estado.Conversa!.Mensagens.Last().Suporte!;
        Assert.Contains("Quero falar com alguém", suporte.Resumo);
        Assert.Null(suporte.LinkWhatsApp);
    }

    [Fact]
    public async Task A_janela_recebe_os_textos_dos_botoes_com_os_nomes_que_ela_usa()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:WhatsAppDoSuporte"] = Numero });
        var janela = app.Janela();
        await janela.PerguntarEEsperarAsync("Quero falar com alguém [pessoa-sem-texto]");

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa");
        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var json = JsonDocument.Parse(await resposta.Content.ReadAsStringAsync());
        var textos = json.RootElement.GetProperty("textos");
        var r = app.Textos.ResumoParaSuporte;
        Assert.Equal(r.Convite, textos.GetProperty("conviteDoResumo").GetString());
        Assert.Equal(r.BotaoWhatsApp, textos.GetProperty("botaoWhatsApp").GetString());
        Assert.Equal(r.BotaoCopiar, textos.GetProperty("botaoCopiar").GetString());
        Assert.Equal(r.Copiado, textos.GetProperty("resumoCopiado").GetString());
        Assert.Equal(r.CopieManualmente, textos.GetProperty("copieManualmente").GetString());
        Assert.Equal(app.Textos.FalhaDeConexao, textos.GetProperty("falhaDeConexao").GetString());

        var suporte = json.RootElement.GetProperty("conversa").GetProperty("mensagens").EnumerateArray().Last().GetProperty("suporte");
        Assert.StartsWith("https://wa.me/" + Numero, suporte.GetProperty("linkWhatsApp").GetString());
        Assert.False(string.IsNullOrEmpty(suporte.GetProperty("resumo").GetString()));
    }

    [Fact]
    public void Resumo_corta_pergunta_longa_e_tira_as_mais_antigas_quando_passa_do_limite()
    {
        var modelo = new ResumoParaSuporteOptions().Modelo;
        var longa = new string('a', 500);

        var umaLonga = Encaminhamento.Resumo(modelo, "SERP", "CH-000001", [longa]);
        var linha = umaLonga.Split('\n').Last();
        Assert.Equal(Encaminhamento.TamanhoMaximoPorPergunta + 2, linha.Length);
        Assert.EndsWith("…", linha);

        var muitas = Enumerable.Range(1, 30).Select(i => $"pergunta {i:00} " + new string('x', 200)).ToList();
        var resumo = Encaminhamento.Resumo(modelo, "SERP", "CH-000001", muitas);
        Assert.True(resumo.Length <= Encaminhamento.TamanhoMaximoDoResumo);
        Assert.Contains("pergunta 30", resumo);
        Assert.DoesNotContain("pergunta 01", resumo);
        Assert.Contains("Protocolo: CH-000001", resumo);
    }

    [Theory]
    [InlineData("553197616899", true)]
    [InlineData("5531997616899", true)]
    [InlineData("3197616899", false)]
    [InlineData("5503197616899", false)]
    [InlineData("55319761689", false)]
    [InlineData("", false)]
    public void Numero_do_suporte_precisa_do_55_e_do_DDD(string numero, bool valido)
    {
        Assert.Equal(valido, Encaminhamento.NumeroValido(numero));
        Assert.Equal(valido, Encaminhamento.LinkDoWhatsApp(numero, "oi") is not null);
    }

    [Fact]
    public void Link_aceita_o_numero_escrito_com_mascara()
    {
        Assert.Equal("https://wa.me/553197616899?text=Ol%C3%A1%0Atudo%20bem%3F",
            Encaminhamento.LinkDoWhatsApp("+55 (31) 9761-6899", "Olá\ntudo bem?"));
    }

    [Fact]
    public void Numero_invalido_impede_o_inicio()
    {
        using var app = new FabricaDoWebchat(banco, new() { ["Chat:WhatsAppDoSuporte"] = "31 9761-6899" });

        var erro = Assert.ThrowsAny<OptionsValidationException>(() => app.CreateClient());
        Assert.Contains("WhatsAppDoSuporte", erro.Message);
    }
}
