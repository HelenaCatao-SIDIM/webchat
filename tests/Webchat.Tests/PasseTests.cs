using System.Net;
using System.Net.Http.Headers;
using Microsoft.IdentityModel.JsonWebTokens;
using Microsoft.IdentityModel.Tokens;
using Webchat.Passe;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>ADR-004, RN-BO-02, RN-IA-01: quem não tem passe válido não entra.</summary>
[Collection(ColecaoDoBanco.Nome)]
public sealed class PasseTests(BancoDeTeste banco)
{
    [Fact]
    public async Task Sem_passe_e_recusado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var resposta = await app.CreateClient().GetAsync("/api/v1/conversa");

        var problema = await ClienteDaJanela.Problema(resposta, HttpStatusCode.Unauthorized);
        Assert.Equal("passe_invalido", problema.Codigo);
    }

    [Fact]
    public async Task Passe_vencido_e_recusado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa", passe: janela.Passe(TimeSpan.FromMinutes(-2)));

        Assert.Equal("passe_invalido", (await ClienteDaJanela.Problema(resposta, HttpStatusCode.Unauthorized)).Codigo);
    }

    [Fact]
    public async Task Passe_assinado_com_outro_segredo_e_recusado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var passe = Assinar(new Dictionary<string, object> { ["sistema"] = "serp", ["tenant_id"] = "t", ["external_user_id"] = "p" },
            "outro-segredo-que-o-webchat-nao-conhece-0123456789");

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa", passe: passe);

        await ClienteDaJanela.Problema(resposta, HttpStatusCode.Unauthorized);
    }

    [Theory]
    [InlineData("sinc", "reports")]   // outro público
    [InlineData("outro", "webchat")]  // outro emissor
    public async Task Passe_de_outro_emissor_ou_publico_e_recusado(string emissor, string publico)
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var passe = Assinar(new Dictionary<string, object> { ["sistema"] = "serp", ["tenant_id"] = "t", ["external_user_id"] = "p" },
            FabricaDoWebchat.Segredo, emissor, publico);

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa", passe: passe);

        await ClienteDaJanela.Problema(resposta, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Passe_com_outro_algoritmo_e_recusado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var passe = Assinar(new Dictionary<string, object> { ["sistema"] = "serp", ["tenant_id"] = "t", ["external_user_id"] = "p" },
            FabricaDoWebchat.Segredo + FabricaDoWebchat.Segredo, algoritmo: SecurityAlgorithms.HmacSha512);

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa", passe: passe);

        await ClienteDaJanela.Problema(resposta, HttpStatusCode.Unauthorized);
    }

    [Fact]
    public async Task Passe_sem_a_pessoa_e_recusado()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela();
        var passe = Assinar(new Dictionary<string, object> { ["sistema"] = "serp", ["tenant_id"] = "t" }, FabricaDoWebchat.Segredo);

        var resposta = await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa", passe: passe);

        Assert.Equal(HttpStatusCode.Unauthorized, resposta.StatusCode);
    }

    [Fact]
    public async Task Sistema_sem_IA_mostra_indisponivel()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela(sistema: "sca");

        var problema = await ClienteDaJanela.Problema(await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa"), HttpStatusCode.ServiceUnavailable);

        Assert.Equal("indisponivel", problema.Codigo);
        Assert.Equal("O Sidinho não está disponível agora. Tente de novo em alguns minutos.", problema.Detail);
    }

    [Fact]
    public async Task Chave_geral_desligada_recusa_todo_passe()
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Chat:Ativo"] = "false" });
        var janela = app.Janela();

        var estado = await ClienteDaJanela.Problema(await janela.EnviarAsync(HttpMethod.Get, "/api/v1/conversa"), HttpStatusCode.ServiceUnavailable);
        var pergunta = await ClienteDaJanela.Problema(await janela.PerguntarAsync("Oi"), HttpStatusCode.ServiceUnavailable);

        Assert.Equal("indisponivel", estado.Codigo);
        Assert.Equal("indisponivel", pergunta.Codigo);
    }

    [Fact]
    public async Task Sistema_do_passe_vale_sem_diferenciar_maiusculas()
    {
        await using var app = new FabricaDoWebchat(banco);
        var janela = app.Janela(sistema: "SERP");

        var estado = await janela.EstadoAsync();

        Assert.Equal("serp", estado.Sistema.Codigo);
        Assert.Equal("SERP", estado.Sistema.Nome);
    }

    [Theory]
    [InlineData(PasseDoChat.SegredoDeDesenvolvimento)]
    [InlineData("curto-demais")]
    public async Task Servico_nao_sobe_com_segredo_de_desenvolvimento_ou_curto(string segredo)
    {
        await using var app = new FabricaDoWebchat(banco, new() { ["Passe:Segredo"] = segredo });

        var erro = Assert.ThrowsAny<Exception>(() => app.CreateClient());

        Assert.Contains("Passe:Segredo", erro.ToString());
    }

    private static string Assinar(Dictionary<string, object> claims, string segredo, string emissor = "sinc", string publico = "webchat",
        string algoritmo = SecurityAlgorithms.HmacSha256) =>
        new JsonWebTokenHandler().CreateToken(new SecurityTokenDescriptor
        {
            Issuer = emissor,
            Audience = publico,
            Expires = DateTime.UtcNow.AddMinutes(5),
            Claims = claims,
            SigningCredentials = new SigningCredentials(PasseDoChat.Chave(segredo), algoritmo),
        });
}
