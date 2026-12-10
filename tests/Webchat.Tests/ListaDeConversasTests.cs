using System.Net;
using System.Text.RegularExpressions;
using Webchat.Administracao;
using Webchat.Tests.Infra;

namespace Webchat.Tests;

/// <summary>
/// Conversas de teste num banco só delas, com nomes na plataforma: a lista, os filtros, os indicadores, a busca pelo
/// protocolo e o detalhe com o caminho da IA (RN-AD-03 a RN-AD-07).
/// </summary>
public sealed partial class CenarioDaLista : IAsyncLifetime
{
    public BancoDeTeste Banco { get; } = new();
    public PlataformaDeTeste Plataforma { get; } = new();
    public FabricaDoWebchat Webchat { get; private set; } = null!;

    public const string Email = "suporte@sidim.com.br";
    public const string Senha = "senha-do-suporte-123";
    public const string Xss = "<b>negrito</b> e <script>alert(1)</script>";

    /// <summary>Respondida e avaliada "ajudou" (Prefeitura de Teste, Maria da Silva).</summary>
    public string Ajudou { get; private set; } = "";
    /// <summary>Orientação mais encaminhamento, avaliada "não ajudou" (tenant sem cliente, pessoa sem cadastro).</summary>
    public string PrecisouDePessoa { get; private set; } = "";
    /// <summary>Aberta por erro na tela.</summary>
    public string PorErro { get; private set; } = "";
    /// <summary>Aberta há 40 dias.</summary>
    public string Antiga { get; private set; } = "";
    /// <summary>A IA falhou.</summary>
    public string ComFalha { get; private set; } = "";

    public string ResumoParaOSuporte { get; private set; } = "";

    public async Task InitializeAsync()
    {
        await Banco.InitializeAsync();
        await Plataforma.InitializeAsync();

        await Plataforma.CriarSistemaAsync("serp", "SERP de Teste");
        var prefeitura = await Plataforma.CriarTenantAsync("serp", "t-prefeitura", "Prefeitura de Teste");
        await Plataforma.CriarTenantAsync("serp", "t-sem-cliente");
        await Plataforma.CriarPessoaAsync(prefeitura, "p-maria", "Maria da Silva");
        var papel = await Plataforma.CriarPapelAsync("Suporte", permissoes: "webchat.conversas");
        await Plataforma.CriarUsuarioAsync(Email, Senha, nome: "Equipe de Suporte", papeis: papel);

        Webchat = new FabricaDoWebchat(Banco, plataforma: Plataforma);

        var maria = Webchat.Janela("t-prefeitura", "p-maria");
        var estado = await maria.PerguntarEEsperarAsync("Como emito uma nota fiscal de serviço?");
        Ajudou = estado.Conversa!.Protocolo;
        Assert.Equal(HttpStatusCode.OK, (await maria.AvaliarAsync(estado.Conversa.Mensagens.Last(m => m.Avaliavel).Id, "ajudou")).StatusCode);

        var joao = Webchat.Janela("t-sem-cliente", "p-joao");
        estado = await joao.PerguntarEEsperarAsync("Preciso anexar o certificado digital [pessoa]");
        PrecisouDePessoa = estado.Conversa!.Protocolo;
        ResumoParaOSuporte = estado.Conversa.Mensagens.Last(m => m.Suporte is not null).Suporte!.Resumo;
        Assert.Equal(HttpStatusCode.OK, (await joao.AvaliarAsync(estado.Conversa.Mensagens.Last(m => m.Avaliavel).Id, "nao_ajudou")).StatusCode);

        var ana = Webchat.Janela("t-prefeitura", "p-ana");
        estado = await ana.PerguntarEEsperarAsync(Xss);
        PorErro = estado.Conversa!.Protocolo;
        await Banco.ExecutarAsync(
            "UPDATE conversas SET origem = 'erro_na_tela', area_da_tela = 'Notas > Emitir', texto_do_erro = 'CNPJ inválido' WHERE protocolo = $1", PorErro);

        var antiga = Webchat.Janela("t-prefeitura", "p-antiga");
        Antiga = (await antiga.PerguntarEEsperarAsync("Uma pergunta antiga")).Conversa!.Protocolo;
        await Banco.ExecutarAsync("UPDATE conversas SET aberta_em = now() - interval '40 days' WHERE protocolo = $1", Antiga);

        var falha = Webchat.Janela("t-sem-cliente", "p-falha");
        ComFalha = (await falha.PerguntarEEsperarAsync("Essa vai falhar [erro]")).Conversa!.Protocolo;
    }

    public async Task DisposeAsync()
    {
        await Webchat.DisposeAsync();
        await Plataforma.DisposeAsync();
        await Banco.DisposeAsync();
    }

    public async Task<ClienteDaAdministracao> EntrarAsync()
    {
        var admin = Webchat.Administracao();
        await admin.EntrarComSucessoAsync(Email, Senha);
        return admin;
    }

    public static IReadOnlyList<string> Protocolos(string html) =>
        LinkDaConversa().Matches(html).Select(m => m.Groups[1].Value).ToList();

    [GeneratedRegex("href=\"/conversas/(CH-\\d{6})\"")]
    private static partial Regex LinkDaConversa();
}

public sealed class ListaDeConversasTests(CenarioDaLista cenario) : IClassFixture<CenarioDaLista>
{
    [Fact]
    public async Task A_lista_mostra_as_conversas_do_periodo_com_os_nomes_da_plataforma()
    {
        var admin = await cenario.EntrarAsync();

        var html = await admin.PaginaAsync("/conversas");

        // Da mais recente para a mais antiga; a de 40 dias fica fora dos últimos 30 dias.
        Assert.Equal([cenario.ComFalha, cenario.PorErro, cenario.PrecisouDePessoa, cenario.Ajudou], CenarioDaLista.Protocolos(html));
        Assert.Contains("SERP de Teste", html);
        Assert.Contains("Prefeitura de Teste", html);
        Assert.Contains("Maria da Silva", html);
        Assert.Contains("t-sem-cliente", html); // sem cliente: o identificador
        Assert.Contains("p-joao", html); // sem cadastro: o identificador
        Assert.Contains("Erro na tela", html);
        Assert.Contains("1 ajudou", html);
        Assert.Contains("1 não ajudou", html);

        var tudo = await admin.PaginaAsync("/conversas?de=&ate=");
        Assert.Equal(5, CenarioDaLista.Protocolos(tudo).Count);
        Assert.Equal(cenario.Antiga, CenarioDaLista.Protocolos(tudo)[^1]);
        Assert.Contains("Todo o período.", tudo);
    }

    [Fact]
    public async Task Os_indicadores_batem_com_as_conversas_de_teste()
    {
        var admin = await cenario.EntrarAsync();

        var html = await admin.PaginaAsync("/conversas");

        Assert.Matches(@"Conversas</span><strong>4</strong>", html);
        Assert.Matches(@"Abertas por erro</span><strong>1</strong>", html);
        Assert.Matches(@"Respostas que ajudaram</span><strong>50%</strong>", html);
        Assert.Contains("1 de 2 avaliadas", html);
        Assert.Matches(@"Precisaram de pessoa</span><strong>25%</strong>", html);
        Assert.Matches(@"Tempo médio de resposta</span><strong>\d+ ms</strong>", html);
        // Três respostas com resultado da IA no período, US$ 0,0001 cada (a falha não tem resultado).
        Assert.Matches(@"Custo estimado da IA</span><strong>US\$ 0,0003</strong>", html);

        var tudo = await admin.PaginaAsync("/conversas?de=&ate=");
        Assert.Matches(@"Conversas</span><strong>5</strong>", tudo);
        Assert.Matches(@"Custo estimado da IA</span><strong>US\$ 0,0004</strong>", tudo);

        var soDoCliente = await admin.PaginaAsync("/conversas?de=&ate=&cliente=serp:t-sem-cliente");
        Assert.Matches(@"Conversas</span><strong>2</strong>", soDoCliente);
        Assert.Matches(@"Precisaram de pessoa</span><strong>50%</strong>", soDoCliente);
        Assert.Matches(@"Respostas que ajudaram</span><strong>0%</strong>", soDoCliente);
    }

    [Theory]
    [InlineData("cliente=serp:t-sem-cliente", "PrecisouDePessoa,ComFalha")]
    [InlineData("cliente=serp:t-prefeitura", "Ajudou,PorErro")]
    [InlineData("sistema=serp", "Ajudou,PrecisouDePessoa,PorErro,ComFalha")]
    [InlineData("sistema=sca", "")]
    [InlineData("origem=erro_na_tela", "PorErro")]
    [InlineData("origem=bolinha", "Ajudou,PrecisouDePessoa,ComFalha")]
    [InlineData("precisou=1", "PrecisouDePessoa")]
    [InlineData("nao_ajudou=1", "PrecisouDePessoa")]
    [InlineData("de=&ate=&cliente=serp:t-prefeitura&origem=bolinha", "Ajudou,Antiga")]
    public async Task Os_filtros_escolhem_as_conversas_certas(string filtro, string esperadas)
    {
        var admin = await cenario.EntrarAsync();
        var protocolos = new Dictionary<string, string>
        {
            ["Ajudou"] = cenario.Ajudou, ["PrecisouDePessoa"] = cenario.PrecisouDePessoa, ["PorErro"] = cenario.PorErro,
            ["Antiga"] = cenario.Antiga, ["ComFalha"] = cenario.ComFalha,
        };

        var html = await admin.PaginaAsync("/conversas?" + filtro);

        var esperado = esperadas.Split(',', StringSplitOptions.RemoveEmptyEntries).Select(n => protocolos[n]).Order().ToList();
        Assert.Equal(esperado, CenarioDaLista.Protocolos(html).Order().ToList());
        if (esperado.Count == 0) Assert.Contains("Nenhuma conversa com esses filtros.", html);
    }

    [Fact]
    public async Task O_periodo_conta_os_dias_no_horario_de_Brasilia()
    {
        var admin = await cenario.EntrarAsync();
        var hoje = DateOnly.FromDateTime(TimeZoneInfo.ConvertTime(DateTimeOffset.UtcNow, ConsultaDeConversas.Brasilia).DateTime);

        var soHoje = await admin.PaginaAsync($"/conversas?de={hoje:yyyy-MM-dd}&ate={hoje:yyyy-MM-dd}");
        var ontem = await admin.PaginaAsync($"/conversas?de=&ate={hoje.AddDays(-1):yyyy-MM-dd}");

        Assert.Equal(4, CenarioDaLista.Protocolos(soHoje).Count);
        Assert.Equal([cenario.Antiga], CenarioDaLista.Protocolos(ontem));
        Assert.Equal(new DateTimeOffset(2026, 12, 10, 3, 0, 0, TimeSpan.Zero), ConsultaDeConversas.InicioDoDia(new DateOnly(2026, 12, 10)));
    }

    [Fact]
    public async Task O_protocolo_do_resumo_enviado_ao_suporte_leva_a_conversa()
    {
        var admin = await cenario.EntrarAsync();
        var protocolo = Regex.Match(cenario.ResumoParaOSuporte, @"CH-\d{6}").Value;
        Assert.Equal(cenario.PrecisouDePessoa, protocolo);

        var busca = await admin.Http.GetAsync("/conversas?protocolo=" + Uri.EscapeDataString(protocolo));
        Assert.Equal(HttpStatusCode.Redirect, busca.StatusCode);
        Assert.Equal("/conversas/" + protocolo, busca.Headers.Location?.OriginalString);

        // Do jeito que alguém digita: minúsculo, sem os zeros, com espaço.
        var numero = int.Parse(protocolo[3..]);
        var digitado = await admin.Http.GetAsync($"/conversas?protocolo=+ch-{numero}+");
        Assert.Equal("/conversas/" + protocolo, digitado.Headers.Location?.OriginalString);
        Assert.Equal("/conversas/" + protocolo, (await admin.Http.GetAsync($"/conversas/ch-{numero}")).Headers.Location?.OriginalString);

        var naoExiste = await admin.PaginaAsync("/conversas?protocolo=CH-999999");
        Assert.Contains("Nenhuma conversa com o protocolo CH-999999", naoExiste);
        Assert.Empty(CenarioDaLista.Protocolos(naoExiste));
        var detalheInexistente = await admin.Http.GetAsync("/conversas/CH-999999");
        Assert.Equal(HttpStatusCode.NotFound, detalheInexistente.StatusCode);
        Assert.Contains("Nenhuma conversa com o protocolo CH-999999", await detalheInexistente.Content.ReadAsStringAsync());
    }

    [Fact]
    public async Task O_detalhe_mostra_as_mensagens_e_o_caminho_da_IA_em_cada_resposta()
    {
        var admin = await cenario.EntrarAsync();

        var html = await admin.PaginaAsync("/conversas/" + cenario.PrecisouDePessoa);

        Assert.Contains("Preciso anexar o certificado digital [pessoa]", html);
        Assert.Contains("Para anexar o certificado, abra Configurações > Certificado digital", html);
        Assert.Contains(cenario.Webchat.Textos.Encaminhamentos.Complemento, html);
        Assert.Contains("t-sem-cliente", html);
        Assert.Contains("p-joao", html);
        Assert.Contains("Caminho da IA", html);
        Assert.Contains("Classificação</dt><dd>Erro de utilizacao", html);
        Assert.Contains("Confiança</dt><dd>Média", html);
        Assert.Contains("Sim: Certificado digital", html);
        Assert.Contains("certificado_digital", html);
        Assert.Contains("Passo simulado.", html);
        Assert.Contains("simulado/Exemplo.cs:10-20", html);
        Assert.Contains("Evidência simulada.", html);
        Assert.Matches(@"Tempo</dt><dd>\d+ ms", html);
        Assert.Contains("150 (100 de entrada, 50 de saída)", html);
        Assert.Contains("US$ 0,0001", html);
        Assert.Contains("Avaliação da pessoa: Não ajudou", html);

        var ajudou = await admin.PaginaAsync("/conversas/" + cenario.Ajudou);
        Assert.Contains("Prefeitura de Teste", ajudou);
        Assert.Contains("Maria da Silva", ajudou);
        Assert.Contains("Classificação</dt><dd>Comportamento esperado", ajudou);
        Assert.Contains("Precisa de pessoa</dt>", ajudou);
        Assert.Contains("Avaliação da pessoa: Ajudou", ajudou);

        var falhou = await admin.PaginaAsync("/conversas/" + cenario.ComFalha);
        Assert.Contains("Sem resposta:", falhou);

        var porErro = await admin.PaginaAsync("/conversas/" + cenario.PorErro);
        Assert.Contains("Notas > Emitir", porErro);
        Assert.Contains("CNPJ inválido", porErro);
    }

    [Fact]
    public async Task Texto_da_conversa_aparece_como_texto_e_nao_vai_para_o_log()
    {
        var admin = await cenario.EntrarAsync();

        var cru = await admin.Http.GetStringAsync("/conversas/" + cenario.PorErro);
        await admin.PaginaAsync("/conversas/" + cenario.Ajudou);
        await admin.PaginaAsync("/conversas");

        Assert.DoesNotContain("<script>alert(1)</script>", cru);
        Assert.DoesNotContain("<b>negrito</b>", cru);
        Assert.Contains("&lt;script&gt;alert(1)&lt;/script&gt;", cru);
        Assert.DoesNotContain(cenario.Webchat.Log, linha => linha.Contains("Como emito uma nota fiscal", StringComparison.Ordinal));
        Assert.DoesNotContain(cenario.Webchat.Log, linha => linha.Contains("CNPJ inválido", StringComparison.Ordinal));
    }

    [Fact]
    public async Task A_lista_pagina_mantendo_os_filtros()
    {
        await using var webchat = new FabricaDoWebchat(cenario.Banco, plataforma: cenario.Plataforma,
            ajustes: new() { ["Administracao:ConversasPorPagina"] = "2", ["Plataforma:RegistrarCatalogoAoIniciar"] = "false" });
        var admin = webchat.Administracao();
        await admin.EntrarComSucessoAsync(CenarioDaLista.Email, CenarioDaLista.Senha);

        var primeira = await admin.PaginaAsync("/conversas?sistema=serp");
        Assert.Equal([cenario.ComFalha, cenario.PorErro], CenarioDaLista.Protocolos(primeira));
        var proxima = Regex.Match(primeira, "href=\"([^\"]+)\">Mais antigas").Groups[1].Value;
        Assert.Contains("sistema=serp", proxima);

        var segunda = await admin.PaginaAsync(proxima);
        Assert.Equal([cenario.PrecisouDePessoa, cenario.Ajudou], CenarioDaLista.Protocolos(segunda));
        Assert.DoesNotContain("Mais antigas", segunda);
        Assert.Contains("Mais recentes", segunda);
    }
}
