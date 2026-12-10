using Microsoft.EntityFrameworkCore;

namespace Webchat.Plataforma;

/// <summary>
/// O banco <c>plataforma</c> do SINC, comum ao SINC, ao ReportS e ao webchat (ADR-003). Só leitura: este contexto
/// não tem migrações, nunca cria nem altera tabelas e recusa <c>SaveChanges</c>. O único texto que o webchat grava lá
/// é o próprio catálogo de permissões, por SQL, em <see cref="CatalogoDePermissoes"/>. O usuário de banco do webchat
/// só pode o que <c>PermissoesDoWebchatNaPlataforma</c> (no SINC) concede.
/// </summary>
public sealed class PlataformaDbContext(DbContextOptions<PlataformaDbContext> options) : DbContext(options)
{
    public IQueryable<UsuarioDaPlataforma> Usuarios => Set<UsuarioDaPlataforma>();
    public IQueryable<Papel> Papeis => Set<Papel>();
    public IQueryable<PapelDoUsuario> PapeisDosUsuarios => Set<PapelDoUsuario>();
    public IQueryable<PermissaoDoPapel> PermissoesDosPapeis => Set<PermissaoDoPapel>();
    public IQueryable<Permissao> Permissoes => Set<Permissao>();
    public IQueryable<SistemaDaPlataforma> Sistemas => Set<SistemaDaPlataforma>();
    public IQueryable<ClienteDaPlataforma> Clientes => Set<ClienteDaPlataforma>();
    public IQueryable<TenantDaPlataforma> Tenants => Set<TenantDaPlataforma>();
    public IQueryable<ParticipanteDaPlataforma> Participantes => Set<ParticipanteDaPlataforma>();

    public override int SaveChanges(bool acceptAllChangesOnSuccess) => throw SoLeitura();

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default) =>
        throw SoLeitura();

    private static InvalidOperationException SoLeitura() =>
        new("A plataforma é só leitura para o webchat (ADR-003); o catálogo de permissões é gravado por CatalogoDePermissoes.");

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        // Só as colunas que o webchat lê. Sem chave estrangeira com o banco do webchat.
        modelBuilder.Entity<UsuarioDaPlataforma>().ToTable("users");
        modelBuilder.Entity<Papel>().ToTable("roles");
        modelBuilder.Entity<PapelDoUsuario>().ToTable("user_roles");
        modelBuilder.Entity<PermissaoDoPapel>().ToTable("role_permissions");
        modelBuilder.Entity<Permissao>().ToTable("permissions");
        modelBuilder.Entity<SistemaDaPlataforma>().ToTable("erp_systems");
        modelBuilder.Entity<ClienteDaPlataforma>().ToTable("customers");
        modelBuilder.Entity<TenantDaPlataforma>().ToTable("clients");
        modelBuilder.Entity<ParticipanteDaPlataforma>().ToTable("client_users");
    }
}

/// <summary>Usuário da SIDIM (<c>users</c>): o mesmo login do SINC e do ReportS.</summary>
public sealed class UsuarioDaPlataforma
{
    public long Id { get; set; }
    public string EmailAddress { get; set; } = "";
    public string PasswordDigest { get; set; } = "";
    public bool Active { get; set; }
    public string? Nome { get; set; }
}

/// <summary>Papel (<c>roles</c>). O protegido é o Administrador, que tem todas as permissões ativas.</summary>
public sealed class Papel
{
    public long Id { get; set; }
    public string Nome { get; set; } = "";
    public bool Protegido { get; set; }
}

public sealed class PapelDoUsuario
{
    public long Id { get; set; }
    public long UserId { get; set; }
    public long RoleId { get; set; }
}

public sealed class PermissaoDoPapel
{
    public long Id { get; set; }
    public long RoleId { get; set; }
    public long PermissionId { get; set; }
}

public sealed class Permissao
{
    public long Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Produto { get; set; } = "";
    public string Grupo { get; set; } = "";
    public string Descricao { get; set; } = "";
    public bool Ativa { get; set; }
}

public sealed class SistemaDaPlataforma
{
    public long Id { get; set; }
    public string Codigo { get; set; } = "";
    public string Nome { get; set; } = "";
}

/// <summary>Cliente da SIDIM (<c>customers</c>).</summary>
public sealed class ClienteDaPlataforma
{
    public long Id { get; set; }
    public string Nome { get; set; } = "";
}

/// <summary>Sistema do cliente (<c>clients</c>): sistema e <c>tenant_id</c>, ligado ou não a um cliente.</summary>
public sealed class TenantDaPlataforma
{
    public long Id { get; set; }
    public string Sistema { get; set; } = "";
    public string? TenantId { get; set; }
    public long? CustomerId { get; set; }
}

/// <summary>Pessoa de um sistema do cliente (<c>client_users</c>). O webchat só usa as confirmadas.</summary>
public sealed class ParticipanteDaPlataforma
{
    public const string Confirmado = "confirmado";

    public long Id { get; set; }
    public long ClientId { get; set; }
    public string? ExternalUserId { get; set; }
    public string? Nome { get; set; }
    public string Estado { get; set; } = "";
}
