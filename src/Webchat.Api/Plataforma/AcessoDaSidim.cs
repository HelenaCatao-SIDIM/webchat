using System.Security.Cryptography;
using System.Text;
using Microsoft.EntityFrameworkCore;

namespace Webchat.Plataforma;

/// <summary>Quem está usando a administração, conferido na plataforma a cada página (RN-AD-02).</summary>
public sealed record UsuarioDaSidim(long Id, string Nome, IReadOnlySet<string> Permissoes)
{
    public bool Pode(string codigo) => Permissoes.Contains(codigo);
}

public enum SituacaoDoAcesso
{
    Liberado,
    /// <summary>E-mail ou senha errados, ou usuário inativo: a mesma resposta, para não revelar quem existe.</summary>
    Recusado,
    /// <summary>Senha certa, mas nenhuma permissão do webchat (RN-AD-02).</summary>
    SemAcesso,
    /// <summary>No meio da sessão: usuário inativo, apagado ou com a senha trocada no SINC.</summary>
    SessaoEncerrada,
}

public sealed record ResultadoDoAcesso(SituacaoDoAcesso Situacao, UsuarioDaSidim? Usuario = null, string? Carimbo = null);

/// <summary>
/// Login com o e-mail e a senha da plataforma (RN-AD-01) e permissões dos papéis (RN-AD-02, ADR-003), do mesmo jeito
/// que o SINC: a soma das permissões ativas dos papéis do usuário; o papel protegido (Administrador) tem todas as
/// ativas e, como no SINC, as do catálogo deste serviço mesmo antes de gravadas. Os escopos de <c>user_roles</c> são
/// ignorados, como no SINC.
/// </summary>
public sealed class AcessoDaSidim(PlataformaDbContext db)
{
    /// <summary>Resumo de uma senha que nunca confere, para quem não existe gastar o mesmo tempo de quem existe.</summary>
    private static readonly Lazy<string> ResumoFalso = new(() => BCrypt.Net.BCrypt.HashPassword(Guid.NewGuid().ToString(), 12));

    public static string NormalizarEmail(string? email) => (email ?? "").Trim().ToLowerInvariant();

    public async Task<ResultadoDoAcesso> EntrarAsync(string? email, string? senha, CancellationToken ct)
    {
        var normalizado = NormalizarEmail(email);
        var usuario = normalizado.Length == 0 ? null : await db.Usuarios.AsNoTracking()
            .Where(u => u.EmailAddress == normalizado)
            .Select(u => new { u.Id, u.Active, u.PasswordDigest, u.Nome, u.EmailAddress })
            .FirstOrDefaultAsync(ct);

        var confere = SenhaConfere(senha ?? "", usuario?.PasswordDigest ?? ResumoFalso.Value);
        if (usuario is null || !confere || !usuario.Active) return new(SituacaoDoAcesso.Recusado);

        var permissoes = await PermissoesAsync(usuario.Id, ct);
        if (permissoes.Count == 0) return new(SituacaoDoAcesso.SemAcesso);

        return new(SituacaoDoAcesso.Liberado,
            new UsuarioDaSidim(usuario.Id, usuario.Nome ?? usuario.EmailAddress, permissoes),
            Carimbo(usuario.PasswordDigest));
    }

    /// <summary>A cada página: o usuário continua ativo, com a mesma senha e com a permissão de ver as conversas.</summary>
    public async Task<ResultadoDoAcesso> ConferirAsync(long id, string? carimbo, CancellationToken ct)
    {
        var usuario = await db.Usuarios.AsNoTracking()
            .Where(u => u.Id == id)
            .Select(u => new { u.Id, u.Active, u.PasswordDigest, u.Nome, u.EmailAddress })
            .FirstOrDefaultAsync(ct);
        if (usuario is null || !usuario.Active || carimbo is null
            || !CryptographicOperations.FixedTimeEquals(Encoding.ASCII.GetBytes(Carimbo(usuario.PasswordDigest)), Encoding.ASCII.GetBytes(carimbo)))
        {
            return new(SituacaoDoAcesso.SessaoEncerrada);
        }

        var permissoes = await PermissoesAsync(usuario.Id, ct);
        if (!permissoes.Contains(CatalogoDePermissoes.Conversas)) return new(SituacaoDoAcesso.SemAcesso);

        return new(SituacaoDoAcesso.Liberado, new UsuarioDaSidim(usuario.Id, usuario.Nome ?? usuario.EmailAddress, permissoes));
    }

    /// <summary>As permissões do webchat que o usuário tem (só as do produto <c>webchat</c>).</summary>
    public async Task<IReadOnlySet<string>> PermissoesAsync(long usuarioId, CancellationToken ct)
    {
        var papeis = await db.PapeisDosUsuarios
            .Where(ur => ur.UserId == usuarioId)
            .Join(db.Papeis, ur => ur.RoleId, r => r.Id, (ur, r) => new { r.Id, r.Protegido })
            .ToListAsync(ct);

        var ativas = db.Permissoes.Where(p => p.Ativa && p.Produto == CatalogoDePermissoes.Produto);
        if (papeis.Any(p => p.Protegido))
        {
            var todas = await ativas.Select(p => p.Codigo).ToListAsync(ct);
            return todas.Concat(CatalogoDePermissoes.Codigos).ToHashSet();
        }

        var ids = papeis.Select(p => p.Id).ToList();
        var codigos = await db.PermissoesDosPapeis
            .Where(rp => ids.Contains(rp.RoleId))
            .Join(ativas, rp => rp.PermissionId, p => p.Id, (rp, p) => p.Codigo)
            .Distinct()
            .ToListAsync(ct);
        return codigos.ToHashSet();
    }

    /// <summary>
    /// Vai no cookie: muda quando a senha muda no SINC, e aí a sessão do webchat acaba, como as do SINC.
    /// É um resumo do resumo da senha; o resumo em si nunca sai da plataforma.
    /// </summary>
    public static string Carimbo(string resumoDaSenha) =>
        Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(resumoDaSenha)))[..24];

    /// <summary>bcrypt, como o <c>has_secure_password</c> do SINC grava. Resumo em formato desconhecido não confere.</summary>
    public static bool SenhaConfere(string senha, string resumo)
    {
        try
        {
            return BCrypt.Net.BCrypt.Verify(senha, resumo);
        }
        catch (BCrypt.Net.SaltParseException)
        {
            return false;
        }
    }
}
