namespace Webchat.Dados;

/// <summary>Conversa de uma pessoa com o Sidinho (Especificação 3, ADR-009).</summary>
public sealed class Conversa
{
    public long Id { get; set; }

    /// <summary><c>CH-</c> seguido de um número sequencial, gerado pelo banco.</summary>
    public string Protocolo { get; set; } = null!;

    public string Sistema { get; set; } = "";
    public string TenantId { get; set; } = "";
    public string ExternalUserId { get; set; } = "";

    public string Origem { get; set; } = "";
    public string Situacao { get; set; } = "";
    public string? Desfecho { get; set; }
    public bool PrecisouDePessoa { get; set; }

    /// <summary>Só nas conversas abertas por erro (M5).</summary>
    public string? AreaDaTela { get; set; }
    public string? TextoDoErro { get; set; }

    public DateTimeOffset AbertaEm { get; set; }
    public DateTimeOffset UltimaMensagemEm { get; set; }
    public DateTimeOffset? EncerradaEm { get; set; }

    public List<Mensagem> Mensagens { get; set; } = new();
}

public sealed class Mensagem
{
    public long Id { get; set; }
    public long ConversaId { get; set; }
    public Conversa Conversa { get; set; } = null!;

    public string Remetente { get; set; } = "";
    public string Tipo { get; set; } = "";
    public string Texto { get; set; } = "";
    public DateTimeOffset EnviadaEm { get; set; }

    /// <summary>Gerada pela janela; o mesmo envio repetido não vira outra pergunta.</summary>
    public Guid? ChaveDeEnvio { get; set; }

    // Pergunta
    public string? SituacaoDaPergunta { get; set; }
    public DateTimeOffset? PendenteDesde { get; set; }
    public DateTimeOffset? ProcessandoDesde { get; set; }
    public int Tentativas { get; set; }

    // Resposta e encaminhamento
    public long? PerguntaId { get; set; }
    public string? Avaliacao { get; set; }
    public DateTimeOffset? AvaliadaEm { get; set; }

    /// <summary>O que a IA devolveu, inteiro (JSON). Só a equipe vê.</summary>
    public string? ResultadoIa { get; set; }
    public int? DuracaoMs { get; set; }
}

/// <summary>Só recebe inclusões; o banco recusa alteração e exclusão.</summary>
public sealed class Evento
{
    public long Id { get; set; }
    public long ConversaId { get; set; }
    public long? MensagemId { get; set; }
    public string Tipo { get; set; } = "";
    public DateTimeOffset Em { get; set; }
    public string Autor { get; set; } = "";

    /// <summary>Dados do evento em JSON, nunca o texto da conversa.</summary>
    public string? Dados { get; set; }
}
