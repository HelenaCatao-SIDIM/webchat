namespace Webchat.Configuracao;

/// <summary>Conferência do passe do chat emitido pelo SINC (ADR-004).</summary>
public sealed class PasseOptions
{
    public const string Secao = "Passe";

    /// <summary>Segredo HS256 compartilhado só entre o SINC e o webchat. Nunca o segredo do painel do SINC.</summary>
    public string Segredo { get; set; } = "";
    public string Emissor { get; set; } = "sinc";
    public string Publico { get; set; } = "webchat";
}

/// <summary>Comportamento da conversa (Especificação 5) e limites do piloto (QA-004).</summary>
public sealed class ChatOptions
{
    public const string Secao = "Chat";

    /// <summary>Chave geral (RN-BO-02). Desligada, todo passe é recusado.</summary>
    public bool Ativo { get; set; } = true;
    public int TamanhoMaximoMensagem { get; set; } = 1000;
    public int PerguntasPorHora { get; set; } = 20;
    public int InatividadeMinutos { get; set; } = 60;
    public int MensagensDeHistorico { get; set; } = 10;
    public int SegundosParaAvisoDeDemora { get; set; } = 20;
    public int ConsultaACadaMs { get; set; } = 2500;
    public TextosOptions Textos { get; set; } = new();
}

/// <summary>Textos do Sidinho (QA-003). <c>{sistema}</c> e <c>{limite}</c> são trocados na hora.</summary>
public sealed class TextosOptions
{
    public string Saudacao { get; set; } = "Oi, eu sou o Sidinho. Posso tirar suas dúvidas sobre o {sistema}. Como posso ajudar?";
    public string Encaminhamento { get; set; } = "Não consegui resolver isso por aqui. Fale com o nosso suporte pelo atendimento, no balão do canto da tela.";
    public string Falha { get; set; } = "Não consegui responder agora. Tente de novo em alguns minutos.";
    public string Indisponivel { get; set; } = "O Sidinho não está disponível agora. Tente de novo em alguns minutos.";
    public string Demora { get; set; } = "Ainda estou verificando. Isso pode levar alguns minutos.";
    public string MensagemGrande { get; set; } = "Sua mensagem passou de {limite} caracteres. Resuma e envie de novo.";
    public string MuitasPerguntas { get; set; } = "Você fez muitas perguntas seguidas. Tente de novo em alguns minutos.";
}

/// <summary>IA de um sistema (ADR-007). A seção <c>Ias</c> é um dicionário pelo código do sistema.</summary>
public sealed class IaOptions
{
    public string NomeDoSistema { get; set; } = "";
    public string? Endereco { get; set; }
    public string? Credencial { get; set; }
    public int TempoLimiteSegundos { get; set; } = 200;

    /// <summary>IA simulada, para desenvolvimento e testes. Nenhum teste chama uma IA de verdade.</summary>
    public bool Simulada { get; set; }
    public int AtrasoSimuladoMs { get; set; } = 1500;

    /// <summary>Endereço absoluto <c>http</c> ou <c>https</c>.</summary>
    public bool TemEndereco(out Uri endereco)
    {
        endereco = null!;
        if (!Uri.TryCreate(Endereco, UriKind.Absolute, out var uri) || uri.Scheme is not ("http" or "https")) return false;
        endereco = uri;
        return true;
    }

    /// <summary>Simulada, ou com endereço e credencial: só assim o sistema tem IA (RN-IA-01).</summary>
    public bool Completa() => Simulada || (TemEndereco(out _) && !string.IsNullOrWhiteSpace(Credencial));
}

/// <summary>Trabalhadores em segundo plano (ADR-006).</summary>
public sealed class TrabalhoOptions
{
    public const string Secao = "Trabalho";

    /// <summary>Desligado só em testes que precisam de perguntas paradas.</summary>
    public bool Ativo { get; set; } = true;
    public int ChamadasSimultaneas { get; set; } = 2;
    public int MinutosEntreVarredurasDeInativas { get; set; } = 5;
}

/// <summary>De onde a janela pode ser aberta em quadro (ADR-005).</summary>
public sealed class JanelaOptions
{
    public const string Secao = "Janela";

    /// <summary>Valor de <c>frame-ancestors</c> da janela. Em produção, qualquer página https.</summary>
    public string QuadroPermitidoEm { get; set; } = "https:";
}
