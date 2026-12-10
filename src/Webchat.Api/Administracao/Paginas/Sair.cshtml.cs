using Microsoft.AspNetCore.Authentication;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Webchat.Administracao.Paginas;

/// <summary>Sair: só por POST (com a proteção contra falsificação de formulário).</summary>
[AllowAnonymous]
public sealed class SairModel : PageModel
{
    public IActionResult OnGet() => Redirect("/conversas");

    public async Task<IActionResult> OnPostAsync()
    {
        await HttpContext.SignOutAsync(ConfiguracaoDaAdministracao.Esquema);
        return Redirect(ConfiguracaoDaAdministracao.CaminhoDoLogin);
    }
}
