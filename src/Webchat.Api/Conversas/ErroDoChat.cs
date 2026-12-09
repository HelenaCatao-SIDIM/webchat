using Microsoft.AspNetCore.Mvc;

namespace Webchat.Conversas;

/// <summary>
/// Recusa esperada, com o texto que a janela mostra. O filtro do passe a transforma em ProblemDetails
/// com o campo <c>codigo</c>, sem passar pelo log de erro.
/// </summary>
public sealed class ErroDoChat(int status, string codigo, string detalhe) : Exception(codigo)
{
    public int Status { get; } = status;
    public string Codigo { get; } = codigo;
    public string Detalhe { get; } = detalhe;

    public static ErroDoChat NaoEncontrada() =>
        new(StatusCodes.Status404NotFound, "nao_encontrada", "Não encontramos essa mensagem na sua conversa.");

    public IResult ComoResultado() => Resultado(Status, Codigo, Detalhe);

    public static IResult Resultado(int status, string codigo, string detalhe) =>
        TypedResults.Problem(Problema(status, codigo, detalhe));

    public static ProblemDetails Problema(int status, string codigo, string detalhe)
    {
        var problema = new ProblemDetails { Status = status, Title = Titulo(status), Detail = detalhe };
        problema.Extensions["codigo"] = codigo;
        return problema;
    }

    private static string Titulo(int status) => status switch
    {
        StatusCodes.Status400BadRequest => "Mensagem recusada",
        StatusCodes.Status401Unauthorized => "Passe recusado",
        StatusCodes.Status404NotFound => "Não encontrada",
        StatusCodes.Status409Conflict => "Ação fora de hora",
        StatusCodes.Status429TooManyRequests => "Muitas perguntas",
        StatusCodes.Status503ServiceUnavailable => "Indisponível",
        _ => "Pedido recusado",
    };
}
