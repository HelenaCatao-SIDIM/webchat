namespace Webchat.Dominio;

// Valores gravados no banco (Especificação 3). Os da fase 2 ficam reservados e o banco já os aceita.

public static class Situacoes
{
    public const string Aberta = "aberta";
    public const string Encerrada = "encerrada";
    public const string AguardandoAtendente = "aguardando_atendente"; // fase 2
    public const string ComAtendente = "com_atendente"; // fase 2
}

public static class Desfechos
{
    public const string NovaConversa = "nova_conversa";
    public const string Inativa = "inativa";
}

public static class Origens
{
    public const string Bolinha = "bolinha";
    public const string ErroNaTela = "erro_na_tela";
}

public static class Remetentes
{
    public const string Pessoa = "pessoa";
    public const string Sidinho = "sidinho";
    public const string Sistema = "sistema";
    public const string Atendente = "atendente"; // fase 2
}

public static class TiposDeMensagem
{
    public const string Saudacao = "saudacao";
    public const string Pergunta = "pergunta";
    public const string Resposta = "resposta";
    public const string Encaminhamento = "encaminhamento";
}

public static class SituacoesDaPergunta
{
    public const string Pendente = "pendente";
    public const string Respondida = "respondida";
    public const string Falhou = "falhou";
}

public static class Avaliacoes
{
    public const string Ajudou = "ajudou";
    public const string NaoAjudou = "nao_ajudou";

    public static bool Valida(string? valor) => valor is Ajudou or NaoAjudou;
}

public static class TiposDeEvento
{
    public const string Aberta = "aberta";
    public const string PerguntaEnviada = "pergunta_enviada";
    public const string IaRespondeu = "ia_respondeu";
    public const string IaFalhou = "ia_falhou";
    public const string PrecisaDePessoa = "precisa_de_pessoa";
    public const string Avaliada = "avaliada";
    public const string Encerrada = "encerrada";

    // Fase 2 (reservados).
    public const string Transferida = "transferida";
    public const string Assumida = "assumida";
    public const string AtendenteRespondeu = "atendente_respondeu";
    public const string DevolvidaAoSidinho = "devolvida_ao_sidinho";
    public const string Reaberta = "reaberta";
}

public static class Autores
{
    public const string Pessoa = "pessoa";
    public const string Sidinho = "sidinho";
    public const string Sistema = "sistema";
    public const string UsuarioSidim = "usuario_sidim";
}

/// <summary>Quem conversa, sempre vindo do passe (RN-CV-01).</summary>
public sealed record Pessoa(string Sistema, string TenantId, string ExternalUserId);
