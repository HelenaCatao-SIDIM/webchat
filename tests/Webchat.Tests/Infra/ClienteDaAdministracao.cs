using System.Net;
using System.Text.RegularExpressions;

namespace Webchat.Tests.Infra;

/// <summary>Faz o que o navegador da equipe da SIDIM faz na administração: formulário com o token, cookie, páginas.</summary>
public sealed partial class ClienteDaAdministracao(HttpClient http)
{
    public HttpClient Http { get; } = http;

    public async Task<HttpResponseMessage> EntrarAsync(string email, string senha, string? voltar = null)
    {
        var token = await TokenAsync("/entrar");
        var campos = new Dictionary<string, string>
        {
            ["email"] = email,
            ["senha"] = senha,
            ["__RequestVerificationToken"] = token,
        };
        if (voltar is not null) campos["voltar"] = voltar;
        return await Http.PostAsync("/entrar", new FormUrlEncodedContent(campos));
    }

    /// <summary>Entra e confere que foi para a lista.</summary>
    public async Task EntrarComSucessoAsync(string email, string senha)
    {
        var resposta = await EntrarAsync(email, senha);
        Assert.True(resposta.StatusCode == HttpStatusCode.Redirect, await resposta.Content.ReadAsStringAsync());
        Assert.Equal("/conversas", resposta.Headers.Location?.OriginalString);
    }

    public async Task<HttpResponseMessage> SairAsync()
    {
        var token = await TokenAsync("/conversas");
        return await Http.PostAsync("/sair", new FormUrlEncodedContent(new Dictionary<string, string> { ["__RequestVerificationToken"] = token }));
    }

    /// <summary>GET de uma página que precisa abrir (200), devolvendo o HTML.</summary>
    public async Task<string> PaginaAsync(string caminho)
    {
        var resposta = await Http.GetAsync(caminho);
        var html = await resposta.Content.ReadAsStringAsync();
        Assert.True(resposta.StatusCode == HttpStatusCode.OK, $"{caminho}: {resposta.StatusCode} {resposta.Headers.Location} {html}");
        return WebUtility.HtmlDecode(html);
    }

    private async Task<string> TokenAsync(string pagina)
    {
        var html = await (await Http.GetAsync(pagina)).Content.ReadAsStringAsync();
        var achado = Token().Match(html);
        Assert.True(achado.Success, "A página não tem o token do formulário: " + html);
        return achado.Groups[1].Value;
    }

    [GeneratedRegex("name=\"__RequestVerificationToken\" type=\"hidden\" value=\"([^\"]+)\"")]
    private static partial Regex Token();
}
