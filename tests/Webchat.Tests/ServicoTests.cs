using System.Net;
using System.Text.Json;
using Npgsql;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>Segurança, saúde, eventos, log e recuperação do trabalhador.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class ServicoTests(BancoDeTeste banco)
{
    [Fact]
    public async Task So_a_janela_pode_ser_aberta_em_quadro()
    {
        await using var app = new FabricaDoWebchat(banco);
        var http = app.CreateClient();

        var janela = await http.GetAsync("/janela/");
        Assert.Equal(HttpStatusCode.OK, janela.StatusCode);
        var csp = string.Join(" ", janela.Headers.GetValues("Content-Security-Policy"));
        Assert.Contains("frame-ancestors https:", csp);
        Assert.Contains("script-src 'self'", csp);
        Assert.False(janela.Headers.Contains("X-Frame-Options"));

        var api = await http.GetAsync("/api/v1/saude");
        Assert.Equal("DENY", api.Headers.GetValues("X-Frame-Options").Single());
        Assert.Contains("frame-ancestors 'none'", api.Headers.GetValues("Content-Security-Policy").Single());
        Assert.Equal("nosniff", api.Headers.GetValues("X-Content-Type-Options").Single());
    }

    [Fact]
    public async Task Pagina_de_teste_so_existe_em_desenvolvimento()
    {
        await using var app = new FabricaDoWebchat(banco);
        var http = app.CreateClient();

        Assert.Equal(HttpStatusCode.NotFound, (await http.GetAsync("/dev/host.html")).StatusCode);
        Assert.Equal(HttpStatusCode.NotFound, (await http.PostAsync("/dev/passe", JsonContent("{}"))).StatusCode);
    }

    [Fact]
    public async Task Saude_mostra_banco_e_IAs_sem_endereco_nem_credencial()
    {
        await using var app = new FabricaDoWebchat(banco, new()
        {
            ["Ias:serp:Endereco"] = "https://ia-secreta.exemplo/api/chat",
            ["Ias:serp:Credencial"] = "credencial-secreta",
        });

        var resposta = await app.CreateClient().GetAsync("/api/v1/saude");
        var corpo = await resposta.Content.ReadAsStringAsync();

        Assert.Equal(HttpStatusCode.OK, resposta.StatusCode);
        using var json = JsonDocument.Parse(corpo);
        Assert.Equal("ok", json.RootElement.GetProperty("banco").GetString());
        Assert.True(json.RootElement.GetProperty("chatAtivo").GetBoolean());
        Assert.Equal("serp", json.RootElement.GetProperty("ias")[0].GetProperty("sistema").GetString());
        Assert.DoesNotContain("secreta", corpo);
    }

    [Fact]
    public async Task Eventos_so_recebem_inclusoes()
    {
        await using var app = new FabricaDoWebchat(banco);
        await app.Janela().PerguntarEEsperarAsync("Gera eventos");

        var alterar = await Assert.ThrowsAsync<PostgresException>(() => banco.ExecutarAsync("UPDATE eventos SET tipo = 'aberta'"));
        var apagar = await Assert.ThrowsAsync<PostgresException>(() => banco.ExecutarAsync("DELETE FROM eventos"));
        var esvaziar = await Assert.ThrowsAsync<PostgresException>(() => banco.ExecutarAsync("TRUNCATE eventos CASCADE"));

        Assert.All([alterar, apagar, esvaziar], e => Assert.Contains("só recebem inclusões", e.MessageText));
    }

    [Fact]
    public async Task Banco_garante_uma_conversa_aberta_e_uma_pergunta_pendente()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();
        var estado = await ClienteDaJanela.Ler(await janela.PerguntarAsync("Pendente"), HttpStatusCode.Accepted);
        var conversaId = await banco.ValorAsync<long>("SELECT id FROM conversas WHERE protocolo = $1", estado.Conversa!.Protocolo);

        await Assert.ThrowsAsync<PostgresException>(() => banco.ExecutarAsync(
            "INSERT INTO conversas (sistema, tenant_id, external_user_id, origem, situacao, precisou_de_pessoa, aberta_em, ultima_mensagem_em) " +
            "VALUES ('serp', $1, $2, 'bolinha', 'aberta', false, now(), now())", janela.Tenant, janela.Pessoa));
        await Assert.ThrowsAsync<PostgresException>(() => banco.ExecutarAsync(
            "INSERT INTO mensagens (conversa_id, remetente, tipo, texto, enviada_em, situacao_da_pergunta, tentativas) " +
            "VALUES ($1, 'pessoa', 'pergunta', 'outra', now(), 'pendente', 0)", conversaId));
    }

    [Fact]
    public async Task Perguntas_concorrentes_da_mesma_pessoa_abrem_uma_conversa_so()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Trabalho:Ativo"] = "false" });
        var janela = app.Janela();

        var respostas = await Task.WhenAll(Enumerable.Range(0, 5).Select(i => janela.PerguntarAsync($"Aba {i}")));

        Assert.Single(respostas, r => r.StatusCode == HttpStatusCode.Accepted);
        Assert.All(respostas.Where(r => r.StatusCode != HttpStatusCode.Accepted), r => Assert.Equal(HttpStatusCode.Conflict, r.StatusCode));
        Assert.Equal(1, await banco.ValorAsync<long>(
            "SELECT count(*) FROM conversas WHERE tenant_id = $1 AND external_user_id = $2", janela.Tenant, janela.Pessoa));
    }

    [Fact]
    public async Task Nenhum_texto_de_conversa_vai_para_o_log()
    {
        const string marca = "MARCA-SIGILOSA-7f3a";
        var ia = new IaDeTeste((p, n) => n switch
        {
            1 => Task.FromResult(IaDeTeste.Resposta($"resposta {marca}")),
            2 => Task.FromResult(IaDeTeste.Resposta($"orientação {marca}", precisaDePessoa: true, motivo: "pedido_de_suporte")),
            3 => Task.FromException<string>(new HttpRequestException($"erro com {marca}")),
            _ => Task.FromResult($"{{ json quebrado {marca}"),
        });
        await using var app = new FabricaDoWebchat(banco, ia: ia);
        var janela = app.Janela();

        var estado = await janela.PerguntarEEsperarAsync($"pergunta 1 {marca}");
        await janela.AvaliarAsync(estado.Conversa!.Mensagens.Last().Id, "nao_ajudou");
        await janela.PerguntarEEsperarAsync($"pergunta 2 {marca}");
        await janela.PerguntarEEsperarAsync($"pergunta 3 {marca}");
        await janela.PerguntarEEsperarAsync($"pergunta 4 {marca}");
        await janela.PerguntarAsync(new string('x', 2000) + marca);
        await janela.NovaAsync();

        Assert.NotEmpty(app.Log);
        Assert.Contains(app.Log, l => l.Contains("respondida em"));
        Assert.Contains(app.Log, l => l.Contains("falhou em"));
        Assert.DoesNotContain(app.Log, l => l.Contains(marca));
    }

    [Fact]
    public async Task Ao_iniciar_pendente_antiga_vira_falha_e_as_outras_sao_respondidas()
    {
        var parado = new Dictionary<string, string?> { ["Trabalho:Ativo"] = "false" };
        var antiga = (await PerguntaPendenteAsync(parado)).Id;
        var recente = await PerguntaPendenteAsync(parado);
        await banco.ExecutarAsync(
            "UPDATE mensagens SET pendente_desde = now() - interval '1 hour', processando_desde = now() - interval '1 hour' WHERE id = $1", antiga);
        await banco.ExecutarAsync("UPDATE mensagens SET processando_desde = now() WHERE id = $1", recente.Id);

        await using var app = new FabricaDoWebchat(banco);
        var depois = await recente.Janela(app).EsperarRespostaAsync();

        Assert.Equal("falhou", await banco.ValorAsync<string>("SELECT situacao_da_pergunta FROM mensagens WHERE id = $1", antiga));
        Assert.Equal("reinicio", await banco.ValorAsync<string>(
            "SELECT dados->>'motivo' FROM eventos WHERE mensagem_id = $1 AND tipo = 'ia_falhou'", antiga));
        Assert.Equal("respondida", depois.Conversa!.Mensagens.Single(m => m.Id == recente.Id).Situacao);
    }

    private async Task<(long Id, Func<FabricaDoWebchat, ClienteDaJanela> Janela)> PerguntaPendenteAsync(Dictionary<string, string?> ajustes)
    {
        await using var app = new FabricaDoWebchat(banco, ajustes);
        var janela = app.Janela();
        var estado = await ClienteDaJanela.Ler(await janela.PerguntarAsync("Fica pendente"), HttpStatusCode.Accepted);
        return (estado.Conversa!.Mensagens.Last().Id, outra => outra.Janela(janela.Tenant, janela.Pessoa));
    }

    private static StringContent JsonContent(string json) => new(json, System.Text.Encoding.UTF8, "application/json");
}
