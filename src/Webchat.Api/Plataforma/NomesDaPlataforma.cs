using Microsoft.EntityFrameworkCore;

namespace Webchat.Plataforma;

/// <summary>
/// Os nomes de sistema, cliente e pessoa que a administração mostra (RN-AD-06). Sem nome cadastrado, quem mostra usa
/// o identificador. Pessoa só confirmada (<c>client_users</c> com <c>external_user_id</c>, ADR-003).
/// </summary>
public sealed class NomesDaPlataforma(PlataformaDbContext db)
{
    public sealed record Chave(string Sistema, string TenantId, string ExternalUserId);

    public sealed class Nomes
    {
        internal Dictionary<string, string> Sistemas { get; } = new(StringComparer.Ordinal);
        internal Dictionary<(string, string), string> Clientes { get; } = new();
        internal Dictionary<(string, string, string), string> Pessoas { get; } = new();

        public string? Sistema(string codigo) => Sistemas.GetValueOrDefault(codigo);
        public string? Cliente(string sistema, string tenantId) => Clientes.GetValueOrDefault((sistema, tenantId));
        public string? Pessoa(string sistema, string tenantId, string externalUserId) =>
            Pessoas.GetValueOrDefault((sistema, tenantId, externalUserId));
    }

    public async Task<Nomes> BuscarAsync(IEnumerable<Chave> chaves, CancellationToken ct)
    {
        var lista = chaves.Distinct().ToList();
        var nomes = new Nomes();

        foreach (var s in await db.Sistemas.AsNoTracking().Select(s => new { s.Codigo, s.Nome }).ToListAsync(ct))
            nomes.Sistemas[s.Codigo] = s.Nome;
        if (lista.Count == 0) return nomes;

        var sistemas = lista.Select(c => c.Sistema).Distinct().ToList();
        var tenants = lista.Select(c => c.TenantId).Distinct().ToList();
        var encontrados = await db.Tenants.AsNoTracking()
            .Where(t => t.TenantId != null && tenants.Contains(t.TenantId) && sistemas.Contains(t.Sistema))
            .GroupJoin(db.Clientes, t => t.CustomerId, c => (long?)c.Id, (t, cs) => new { t, cs })
            .SelectMany(x => x.cs.DefaultIfEmpty(), (x, c) => new { x.t.Id, x.t.Sistema, TenantId = x.t.TenantId!, Cliente = c == null ? null : c.Nome })
            .ToListAsync(ct);

        var porTenant = new Dictionary<(string, string), long>();
        foreach (var t in encontrados)
        {
            porTenant[(t.Sistema, t.TenantId)] = t.Id;
            if (!string.IsNullOrWhiteSpace(t.Cliente)) nomes.Clientes[(t.Sistema, t.TenantId)] = t.Cliente;
        }
        if (porTenant.Count == 0) return nomes;

        var idsDosTenants = porTenant.Values.Distinct().ToList();
        var pessoas = lista.Select(c => c.ExternalUserId).Distinct().ToList();
        var participantes = await db.Participantes.AsNoTracking()
            .Where(p => idsDosTenants.Contains(p.ClientId) && p.ExternalUserId != null && pessoas.Contains(p.ExternalUserId)
                && p.Estado == ParticipanteDaPlataforma.Confirmado)
            .Select(p => new { p.ClientId, ExternalUserId = p.ExternalUserId!, p.Nome })
            .ToListAsync(ct);
        var porId = porTenant.ToDictionary(kv => kv.Value, kv => kv.Key);
        foreach (var p in participantes)
        {
            if (string.IsNullOrWhiteSpace(p.Nome) || !porId.TryGetValue(p.ClientId, out var tenant)) continue;
            nomes.Pessoas[(tenant.Item1, tenant.Item2, p.ExternalUserId)] = p.Nome;
        }

        return nomes;
    }
}
