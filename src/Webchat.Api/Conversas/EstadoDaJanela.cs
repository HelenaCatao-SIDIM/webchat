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

public sealed record TextosDaJanela(string Falha, string Demora, string Indisponivel);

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
    string? Avaliacao);

public sealed record PerguntaEnviada(string? Texto, Guid? ChaveDeEnvio);

public sealed record AvaliacaoEnviada(string? Avaliacao);
