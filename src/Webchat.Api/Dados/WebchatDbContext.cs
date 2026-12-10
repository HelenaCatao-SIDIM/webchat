using Microsoft.AspNetCore.DataProtection.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore;
using Webchat.Dominio;

namespace Webchat.Dados;

public sealed class WebchatDbContext(DbContextOptions<WebchatDbContext> options) : DbContext(options), IDataProtectionKeyContext
{
    public DbSet<Conversa> Conversas => Set<Conversa>();
    public DbSet<Mensagem> Mensagens => Set<Mensagem>();
    public DbSet<Evento> Eventos => Set<Evento>();

    /// <summary>Chaves do cookie da administração (Data Protection), para valerem depois de reiniciar.</summary>
    public DbSet<DataProtectionKey> DataProtectionKeys => Set<DataProtectionKey>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.HasSequence<long>("conversas_protocolo_seq");

        modelBuilder.Entity<Conversa>(e =>
        {
            e.ToTable("conversas", t =>
            {
                t.HasCheckConstraint("ck_conversas_origem", Em("origem", Origens.Bolinha, Origens.ErroNaTela));
                t.HasCheckConstraint("ck_conversas_situacao", Em("situacao",
                    Situacoes.Aberta, Situacoes.Encerrada, Situacoes.AguardandoAtendente, Situacoes.ComAtendente));
                t.HasCheckConstraint("ck_conversas_desfecho",
                    "desfecho IS NULL OR " + Em("desfecho", Desfechos.NovaConversa, Desfechos.Inativa));
            });
            e.Property(c => c.Protocolo).HasMaxLength(20)
                .HasDefaultValueSql("'CH-' || lpad(nextval('conversas_protocolo_seq')::text, 6, '0')");
            e.HasIndex(c => c.Protocolo).IsUnique();
            e.Property(c => c.Sistema).HasMaxLength(50);
            e.Property(c => c.TenantId).HasMaxLength(100);
            e.Property(c => c.ExternalUserId).HasMaxLength(100);
            e.Property(c => c.Origem).HasMaxLength(20);
            e.Property(c => c.Situacao).HasMaxLength(30);
            e.Property(c => c.Desfecho).HasMaxLength(30);
            e.Property(c => c.AreaDaTela).HasMaxLength(300);
            e.Property(c => c.TextoDoErro).HasMaxLength(500);

            // RN-CV-02: no máximo uma conversa aberta por pessoa, sistema e cliente.
            e.HasIndex(c => new { c.Sistema, c.TenantId, c.ExternalUserId })
                .IsUnique()
                .HasFilter($"situacao = '{Situacoes.Aberta}'")
                .HasDatabaseName("ix_conversas_uma_aberta_por_pessoa");
            e.HasIndex(c => new { c.Sistema, c.TenantId, c.ExternalUserId, c.AbertaEm });
            e.HasIndex(c => new { c.Situacao, c.UltimaMensagemEm });
            // A lista da administração, da mais recente para a mais antiga (RN-AD-03).
            e.HasIndex(c => c.AbertaEm);
        });

        modelBuilder.Entity<Mensagem>(e =>
        {
            e.ToTable("mensagens", t =>
            {
                t.HasCheckConstraint("ck_mensagens_remetente", Em("remetente",
                    Remetentes.Pessoa, Remetentes.Sidinho, Remetentes.Sistema, Remetentes.Atendente));
                t.HasCheckConstraint("ck_mensagens_tipo", Em("tipo",
                    TiposDeMensagem.Saudacao, TiposDeMensagem.Pergunta, TiposDeMensagem.Resposta, TiposDeMensagem.Encaminhamento));
                t.HasCheckConstraint("ck_mensagens_situacao_da_pergunta", "situacao_da_pergunta IS NULL OR " + Em("situacao_da_pergunta",
                    SituacoesDaPergunta.Pendente, SituacoesDaPergunta.Respondida, SituacoesDaPergunta.Falhou));
                t.HasCheckConstraint("ck_mensagens_avaliacao",
                    "avaliacao IS NULL OR " + Em("avaliacao", Avaliacoes.Ajudou, Avaliacoes.NaoAjudou));
            });
            e.Property(m => m.Remetente).HasMaxLength(20);
            e.Property(m => m.Tipo).HasMaxLength(20);
            e.Property(m => m.SituacaoDaPergunta).HasMaxLength(20);
            e.Property(m => m.Avaliacao).HasMaxLength(20);
            e.Property(m => m.ResultadoIa).HasColumnType("jsonb");
            e.HasOne(m => m.Conversa).WithMany(c => c.Mensagens)
                .HasForeignKey(m => m.ConversaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Mensagem>().WithMany().HasForeignKey(m => m.PerguntaId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(m => new { m.ConversaId, m.ChaveDeEnvio }).IsUnique().HasFilter("chave_de_envio IS NOT NULL");
            e.HasIndex(m => new { m.ConversaId, m.Id });
            e.HasIndex(m => m.PendenteDesde).HasFilter($"situacao_da_pergunta = '{SituacoesDaPergunta.Pendente}'")
                .HasDatabaseName("ix_mensagens_perguntas_pendentes");

            // ADR-006: uma pergunta pendente por conversa, garantido pelo banco.
            e.HasIndex(m => m.ConversaId).IsUnique().HasFilter($"situacao_da_pergunta = '{SituacoesDaPergunta.Pendente}'")
                .HasDatabaseName("ix_mensagens_uma_pendente_por_conversa");
        });

        modelBuilder.Entity<Evento>(e =>
        {
            e.ToTable("eventos", t =>
            {
                t.HasCheckConstraint("ck_eventos_autor", Em("autor",
                    Autores.Pessoa, Autores.Sidinho, Autores.Sistema, Autores.UsuarioSidim));
                t.HasCheckConstraint("ck_eventos_tipo", Em("tipo",
                    TiposDeEvento.Aberta, TiposDeEvento.PerguntaEnviada, TiposDeEvento.IaRespondeu, TiposDeEvento.IaFalhou,
                    TiposDeEvento.PrecisaDePessoa, TiposDeEvento.Avaliada, TiposDeEvento.Encerrada,
                    TiposDeEvento.Transferida, TiposDeEvento.Assumida, TiposDeEvento.AtendenteRespondeu,
                    TiposDeEvento.DevolvidaAoSidinho, TiposDeEvento.Reaberta));
            });
            e.Property(v => v.Tipo).HasMaxLength(30);
            e.Property(v => v.Autor).HasMaxLength(20);
            e.Property(v => v.Dados).HasColumnType("jsonb");
            e.HasOne<Conversa>().WithMany().HasForeignKey(v => v.ConversaId).OnDelete(DeleteBehavior.Restrict);
            e.HasOne<Mensagem>().WithMany().HasForeignKey(v => v.MensagemId).OnDelete(DeleteBehavior.Restrict);
            e.HasIndex(v => new { v.ConversaId, v.Em });
            e.HasIndex(v => new { v.Tipo, v.Em });
        });
    }

    private static string Em(string coluna, params string[] valores) =>
        $"{coluna} IN ({string.Join(", ", valores.Select(v => $"'{v}'"))})";
}
