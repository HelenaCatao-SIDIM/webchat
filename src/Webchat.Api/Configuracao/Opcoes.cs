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

    /// <summary>
    /// WhatsApp do suporte, só dígitos com o 55 (ADR-011). O encaminhamento oferece um link para a pessoa mandar
    /// o resumo da conversa a esse número. Vazio, só o botão "Copiar resumo" aparece.
    /// </summary>
    public string WhatsAppDoSuporte { get; set; } = "";

    public TextosOptions Textos { get; set; } = new();
}

/// <summary>
/// Todos os textos que a pessoa vê, num lugar só (<c>Chat:Textos</c>), revisados pela Helena em 09/12/2026 (QA-003).
/// <c>{sistema}</c> e <c>{limite}</c> são trocados na hora. Os padrões abaixo repetem o <c>appsettings.json</c>.
/// </summary>
public sealed class TextosOptions
{
    public string Saudacao { get; set; } = "Oi, eu sou o Sidinho, seu assistente virtual do {sistema}. Como posso te ajudar hoje?";
    public string Falha { get; set; } = "Não consegui processar sua pergunta agora. Tente novamente em instantes.";
    public string Demora { get; set; } = "Ainda estou analisando sua pergunta. Isso pode levar um pouco mais de tempo.";
    public string Indisponivel { get; set; } = "Estou indisponível no momento. Caso precise de ajuda, utilize o balão de atendimento no canto da tela.";
    public string MensagemGrande { get; set; } = "Sua mensagem ultrapassou o limite de {limite} caracteres. Resuma sua pergunta e envie novamente.";
    public string MuitasPerguntas { get; set; } = "Você atingiu o limite temporário de mensagens. Tente novamente mais tarde.";

    public string MensagemVazia { get; set; } = "Escreva sua pergunta antes de enviar.";
    public string PerguntaPendente { get; set; } = "Aguarde a resposta anterior para enviar uma nova pergunta.";
    public string NovaConversaPendente { get; set; } = "Aguarde a resposta anterior para começar uma nova conversa.";
    public string FalhaDeConexao { get; set; } = "Não foi possível conectar ao Sidinho. Verifique sua conexão e tente novamente.";
    public string FalhaDeIdentificacao { get; set; } = "Não foi possível identificar seu usuário. Feche a janela e abra novamente.";
    public string SoAUltimaPergunta { get; set; } = "Só a última pergunta sem resposta pode ser enviada de novo.";
    public string AvaliacaoInvalida { get; set; } = "Escolha Sim ou Não.";
    public string NaoAvaliavel { get; set; } = "Essa mensagem não pode ser avaliada.";
    public string JaAvaliada { get; set; } = "Você já avaliou essa resposta.";
    public string NaoEncontrada { get; set; } = "Não encontramos essa mensagem na sua conversa.";

    public EncaminhamentosOptions Encaminhamentos { get; set; } = new();
    public ResumoParaSuporteOptions ResumoParaSuporte { get; set; } = new();
}

/// <summary>RN-CV-08: o texto do encaminhamento depende do motivo que a IA devolveu (ver <c>Conversas.Encaminhamento</c>).</summary>
public sealed class EncaminhamentosOptions
{
    /// <summary>A IA não teve certeza ou não respondeu; também todo motivo sem texto próprio.</summary>
    public string Padrao { get; set; } = "Não tenho informações suficientes para te orientar com segurança. Nossa equipe de suporte pode te ajudar pelo balão de atendimento no canto da tela.";
    public string Atendente { get; set; } = "Você pode falar diretamente com nossa equipe de suporte pelo balão de atendimento no canto da tela.";
    public string Xingamento { get; set; } = "Quero te ajudar a resolver essa situação. Para um atendimento mais direcionado, entre em contato com nossa equipe de suporte pelo balão de atendimento no canto da tela.";
    public string Irritacao { get; set; } = "Entendo sua frustração. Nossa equipe de suporte poderá analisar melhor a situação pelo balão de atendimento no canto da tela.";
    public string Repeticao { get; set; } = "Percebi que sua dúvida ainda não foi esclarecida. Recomendo falar com nossa equipe de suporte pelo balão de atendimento no canto da tela.";
    public string Chamado { get; set; } = "Não tenho acesso ao andamento dos chamados. Você pode consultar nossa equipe de suporte pelo balão de atendimento no canto da tela.";
    public string JuridicoComercial { get; set; } = "Esse assunto precisa ser tratado pela nossa equipe responsável. Entre em contato pelo balão de atendimento no canto da tela.";

    /// <summary>Depois de uma orientação da IA que tem uma etapa da equipe (certificado, extrato, medida de referência...).</summary>
    public string Complemento { get; set; } = "Para dar continuidade a esse procedimento, entre em contato com nossa equipe de suporte pelo balão de atendimento no canto da tela.";
}

/// <summary>
/// ADR-011: o resumo que a pessoa manda ao suporte pelo WhatsApp ou cola no balão de atendimento.
/// O <c>Modelo</c> aceita <c>{sistema}</c>, <c>{protocolo}</c> e <c>{perguntas}</c>.
/// </summary>
public sealed class ResumoParaSuporteOptions
{
    public string Convite { get; set; } = "Para não precisar explicar tudo de novo, envie este resumo para a nossa equipe:";
    public string BotaoWhatsApp { get; set; } = "Enviar pelo WhatsApp";
    public string BotaoCopiar { get; set; } = "Copiar resumo";
    public string Copiado { get; set; } = "Resumo copiado. Cole na conversa com o suporte.";
    public string CopieManualmente { get; set; } = "Selecione o texto abaixo e copie.";
    public string Modelo { get; set; } = "Olá, vim do Sidinho, o assistente do {sistema}, e preciso de ajuda da equipe de suporte.\nProtocolo: {protocolo}\nO que eu perguntei:\n{perguntas}";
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

/// <summary>O banco <c>plataforma</c> do SINC (ADR-003). A conexão fica em <c>ConnectionStrings:Plataforma</c>.</summary>
public sealed class PlataformaOptions
{
    public const string Secao = "Plataforma";

    /// <summary>Grava o catálogo de permissões do webchat ao subir o serviço.</summary>
    public bool RegistrarCatalogoAoIniciar { get; set; } = true;

    /// <summary>De <c>ConnectionStrings:Plataforma</c>. Vazia: a janela funciona e a administração fica fora.</summary>
    public string Conexao { get; set; } = "";

    public bool Configurada => !string.IsNullOrWhiteSpace(Conexao);
}

/// <summary>A administração (capítulo 7 da Especificação).</summary>
public sealed class AdministracaoOptions
{
    public const string Secao = "Administracao";

    /// <summary>Sem uso por esse tempo, a sessão da administração acaba. Renovada a cada página.</summary>
    public int HorasDeSessao { get; set; } = 12;

    public int ConversasPorPagina { get; set; } = 50;

    /// <summary>Tentativas erradas de login por e-mail em <see cref="MinutosDeTentativas"/> minutos; depois, espera.</summary>
    public int TentativasDeLogin { get; set; } = 10;
    public int MinutosDeTentativas { get; set; } = 3;
}
