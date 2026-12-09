using Microsoft.Extensions.Options;
using Webchat.Configuracao;

namespace Webchat.Seguranca;

/// <summary>
/// ADR-005: só a janela pode ser aberta em quadro (por páginas https); o resto do webchat, nunca.
/// A janela roda com uma CSP que só aceita os arquivos do próprio webchat.
/// </summary>
public static class CabecalhosDeSeguranca
{
    public static IApplicationBuilder UseCabecalhosDeSeguranca(this IApplicationBuilder app) =>
        app.Use((http, proximo) =>
        {
            var cabecalhos = http.Response.Headers;
            cabecalhos.XContentTypeOptions = "nosniff";
            cabecalhos["Referrer-Policy"] = "no-referrer";

            var caminho = http.Request.Path;
            if (caminho.StartsWithSegments("/janela"))
            {
                var quadro = http.RequestServices.GetRequiredService<IOptions<JanelaOptions>>().Value.QuadroPermitidoEm;
                cabecalhos.ContentSecurityPolicy =
                    "default-src 'none'; script-src 'self'; style-src 'self'; img-src 'self' data:; connect-src 'self'; " +
                    $"base-uri 'none'; form-action 'none'; frame-ancestors {quadro}";
            }
            else if (!caminho.StartsWithSegments("/dev"))
            {
                cabecalhos.XFrameOptions = "DENY";
                cabecalhos.ContentSecurityPolicy = "frame-ancestors 'none'";
            }

            return proximo(http);
        });
}
