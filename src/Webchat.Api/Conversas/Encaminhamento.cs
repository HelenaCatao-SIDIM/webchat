using System.Text.RegularExpressions;
using Webchat.Configuracao;

namespace Webchat.Conversas;

/// <summary>
/// RN-CV-08 e ADR-011: o texto do encaminhamento pelo motivo da IA, e o resumo que a pessoa manda ao suporte
/// pelo WhatsApp ou cola no balão de atendimento.
/// </summary>
public static partial class Encaminhamento
{
    /// <summary>Motivos que o SERPIA devolve e que têm texto próprio. Os outros usam o padrão ou o complemento.</summary>
    public static class Motivos
    {
        public const string PedidoDeSuporte = "pedido_de_suporte";
        public const string Xingamento = "xingamento";
        public const string Exaltacao = "exaltacao";
        public const string Repeticao = "repeticao";
        public const string AndamentoDeDemanda = "andamento_de_demanda";
        public const string JuridicoComercial = "juridico_comercial";
    }

    public const int TamanhoMaximoDoResumo = 1500;
    public const int TamanhoMaximoPorPergunta = 300;

    /// <summary>
    /// O texto do encaminhamento. Motivo com texto próprio usa o dele. Os outros usam o complemento quando a IA
    /// mostrou uma orientação antes (o Sidinho ajudou, mas há uma etapa da equipe) e o padrão quando não mostrou.
    /// </summary>
    public static string Texto(EncaminhamentosOptions textos, string? motivo, bool depoisDeOrientacao) => motivo switch
    {
        Motivos.PedidoDeSuporte => textos.Atendente,
        Motivos.Xingamento => textos.Xingamento,
        Motivos.Exaltacao => textos.Irritacao,
        Motivos.Repeticao => textos.Repeticao,
        Motivos.AndamentoDeDemanda => textos.Chamado,
        Motivos.JuridicoComercial => textos.JuridicoComercial,
        _ => depoisDeOrientacao ? textos.Complemento : textos.Padrao,
    };

    /// <summary>
    /// O resumo para o suporte: o modelo com o sistema, o protocolo e as perguntas da pessoa, nas palavras dela.
    /// Cada pergunta vai numa linha, cortada em <see cref="TamanhoMaximoPorPergunta"/>; se o resumo passar de
    /// <see cref="TamanhoMaximoDoResumo"/>, as perguntas mais antigas saem primeiro (o protocolo leva à conversa inteira).
    /// </summary>
    public static string Resumo(string modelo, string sistema, string protocolo, IReadOnlyList<string> perguntas)
    {
        var linhas = perguntas.Select(Linha).Where(l => l.Length > 2).ToList();
        var resumo = Montar(modelo, sistema, protocolo, linhas);
        while (resumo.Length > TamanhoMaximoDoResumo && linhas.Count > 1)
        {
            linhas.RemoveAt(0);
            resumo = Montar(modelo, sistema, protocolo, linhas);
        }
        return resumo.Length > TamanhoMaximoDoResumo ? resumo[..(TamanhoMaximoDoResumo - 1)] + "…" : resumo;
    }

    /// <summary>Link que abre o WhatsApp com o resumo escrito, para a pessoa só enviar. Sem número, não há link.</summary>
    public static string? LinkDoWhatsApp(string? numero, string resumo)
    {
        var digitos = new string((numero ?? "").Where(char.IsAsciiDigit).ToArray());
        return NumeroValido(digitos) ? $"https://wa.me/{digitos}?text={Uri.EscapeDataString(resumo)}" : null;
    }

    /// <summary>Número brasileiro com o 55, DDD e 8 ou 9 dígitos.</summary>
    public static bool NumeroValido(string digitos) => NumeroBrasileiro().IsMatch(digitos);

    private static string Montar(string modelo, string sistema, string protocolo, List<string> linhas) =>
        modelo.Replace("{sistema}", sistema).Replace("{protocolo}", protocolo).Replace("{perguntas}", string.Join('\n', linhas));

    private static string Linha(string pergunta)
    {
        var texto = Espacos().Replace(pergunta, " ").Trim();
        if (texto.Length > TamanhoMaximoPorPergunta) texto = texto[..(TamanhoMaximoPorPergunta - 1)].TrimEnd() + "…";
        return "- " + texto;
    }

    [GeneratedRegex(@"\s+")]
    private static partial Regex Espacos();

    [GeneratedRegex(@"\A55[1-9][1-9]9?[0-9]{8}\z")]
    private static partial Regex NumeroBrasileiro();
}
