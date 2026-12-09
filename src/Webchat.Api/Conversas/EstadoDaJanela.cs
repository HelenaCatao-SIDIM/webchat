namespace Webchat.Conversas;

/// <summary>Tudo o que a janela precisa para se desenhar. Toda rota da conversa devolve este estado.</summary>
public sealed record EstadoDaJanela(
    SistemaDaJanela Sistema,
    string Saudacao,
    TextosDaJanela Textos,
    int TamanhoMaximoMensagem,
    int SegundosParaAvisoDeDemora,
    int ConsultaACadaMs,
    ConversaDaJanela? Conversa);

public sealed record SistemaDaJanela(string Codigo, string Nome);

public sealed record TextosDaJanela(
    string Falha,
    string Demora,
    string Indisponivel,
    string FalhaDeConexao,
    string ConviteDoResumo,
    string BotaoWhatsApp,
    string BotaoCopiar,
    string ResumoCopiado,
    string CopieManualmente);

public sealed record ConversaDaJanela(
    string Protocolo,
    bool AguardandoResposta,
    IReadOnlyList<MensagemDaJanela> Mensagens);

public sealed record MensagemDaJanela(
    long Id,
    string Remetente,
    string Tipo,
    string Texto,
    DateTimeOffset EnviadaEm,
    string? Situacao,
    int? PendenteHaSegundos,
    bool PodeTentarDeNovo,
    bool Avaliavel,
    string? Avaliacao,
    SuporteDaJanela? Suporte = null);

/// <summary>ADR-011: o resumo da conversa para o suporte e o link do WhatsApp (nulo sem número configurado).</summary>
public sealed record SuporteDaJanela(string Resumo, string? LinkWhatsApp);

public sealed record PerguntaEnviada(string? Texto, Guid? ChaveDeEnvio);

public sealed record AvaliacaoEnviada(string? Avaliacao);
