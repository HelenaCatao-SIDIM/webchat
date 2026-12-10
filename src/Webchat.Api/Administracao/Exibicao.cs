using System.Globalization;
using System.Text;
using Webchat.Dominio;

namespace Webchat.Administracao;

/// <summary>
/// Como a administração mostra os valores gravados: datas no horário de Brasília e nomes em português para a equipe
/// da SIDIM. Não são textos para quem usa o ERP (esses ficam em <c>Chat:Textos</c>).
/// </summary>
public static class Exibicao
{
    private static readonly CultureInfo Brasil = CultureInfo.GetCultureInfo("pt-BR");

    public static string Data(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, ConsultaDeConversas.Brasilia).ToString("dd/MM/yyyy HH:mm", Brasil);

    public static string Hora(DateTimeOffset utc) =>
        TimeZoneInfo.ConvertTime(utc, ConsultaDeConversas.Brasilia).ToString("HH:mm:ss", Brasil);

    public static string Numero(long valor) => valor.ToString("N0", Brasil);

    public static string Percentual(double? valor) => valor is double v ? v.ToString("0.#", Brasil) + "%" : "—";

    public static string Tempo(double? ms) => ms switch
    {
        null => "—",
        < 1000 => ((double)ms).ToString("0", Brasil) + " ms",
        _ => ((double)ms / 1000).ToString("0.0", Brasil) + " s",
    };

    public static string Custo(decimal? usd) => usd is decimal v ? "US$ " + v.ToString("0.0000", Brasil) : "—";

    public static string Origem(string origem) => origem switch
    {
        Origens.Bolinha => "Bolinha",
        Origens.ErroNaTela => "Erro na tela",
        _ => origem,
    };

    public static string Situacao(string situacao, string? desfecho) => (situacao, desfecho) switch
    {
        (Situacoes.Aberta, _) => "Aberta",
        (Situacoes.Encerrada, Desfechos.NovaConversa) => "Encerrada: a pessoa começou outra",
        (Situacoes.Encerrada, Desfechos.Inativa) => "Encerrada por inatividade",
        (Situacoes.Encerrada, _) => "Encerrada",
        _ => situacao,
    };

    public static string Confianca(string? confianca) => confianca?.ToLowerInvariant() switch
    {
        null => "—",
        "alta" => "Alta",
        "media" or "média" => "Média",
        "baixa" => "Baixa",
        _ => confianca,
    };

    /// <summary>"ComportamentoEsperado" vira "Comportamento esperado".</summary>
    public static string Classificacao(string? classificacao)
    {
        if (string.IsNullOrWhiteSpace(classificacao)) return "—";
        var texto = new StringBuilder();
        foreach (var c in classificacao.Trim())
        {
            if (char.IsUpper(c) && texto.Length > 0) texto.Append(' ').Append(char.ToLowerInvariant(c));
            else texto.Append(c == '_' ? ' ' : c);
        }
        return texto.ToString();
    }

    /// <summary>Os motivos de "precisa de pessoa": os do SERPIA (Arquitetura) e os do próprio webchat.</summary>
    public static string MotivoDoEncaminhamento(string? motivo) => motivo switch
    {
        null => "—",
        "xingamento" => "Xingamento",
        "exaltacao" => "Pessoa exaltada",
        "repeticao" => "Repetiu a mesma pergunta",
        "pedido_de_suporte" => "Pediu atendimento",
        "andamento_de_demanda" => "Andamento de uma demanda",
        "juridico_comercial" => "Assunto jurídico ou comercial",
        "medida_de_referencia" => "Medida de referência",
        "certificado_digital" => "Certificado digital",
        "extrato_bancario" => "Extrato bancário",
        "nota_aguardando" => "Nota aguardando",
        "filtro_nao_encontrado" => "Filtro não encontrado",
        "baixa_confianca" => "Baixa confiança",
        "linguagem_interna" => "Linguagem interna",
        "resposta_fora_do_escopo" => "Fora do escopo",
        "sem_sintese" => "Sem síntese",
        "indicado_na_analise" => "Indicado pela IA na análise",
        "contato_externo" => "Texto citava WhatsApp ou telefone (não mostrado)",
        "resposta_vazia" => "A IA não deu texto",
        _ => motivo,
    };

    /// <summary>Os motivos do evento <c>ia_falhou</c> (Arquitetura).</summary>
    public static string MotivoDaFalha(string? motivo) => motivo switch
    {
        null => "Falhou",
        "fora_do_ar" => "IA fora do ar",
        "credencial_recusada" => "A IA recusou a credencial do webchat",
        "erro" => "Erro da IA",
        "tempo_limite" => "A IA passou do tempo limite",
        "resposta_invalida" => "Resposta fora do contrato",
        "sem_ia" => "Sistema sem IA configurada",
        "reinicio" => "O serviço reiniciou durante a pergunta",
        "sem_resposta" => "Ficou sem resposta",
        _ => motivo,
    };

    public static string Avaliacao(string? avaliacao) => avaliacao switch
    {
        Avaliacoes.Ajudou => "Ajudou",
        Avaliacoes.NaoAjudou => "Não ajudou",
        _ => "Sem avaliação",
    };
}
