using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Npgsql.EntityFrameworkCore.PostgreSQL.Metadata;

#nullable disable

namespace Webchat.Dados.Migracoes
{
    /// <inheritdoc />
    public partial class Inicial : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateSequence(
                name: "conversas_protocolo_seq");

            migrationBuilder.CreateTable(
                name: "conversas",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    protocolo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValueSql: "'CH-' || lpad(nextval('conversas_protocolo_seq')::text, 6, '0')"),
                    sistema = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    tenant_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    external_user_id = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    origem = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    situacao = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    desfecho = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    precisou_de_pessoa = table.Column<bool>(type: "boolean", nullable: false),
                    area_da_tela = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    texto_do_erro = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    aberta_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    ultima_mensagem_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    encerrada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_conversas", x => x.id);
                    table.CheckConstraint("ck_conversas_desfecho", "desfecho IS NULL OR desfecho IN ('nova_conversa', 'inativa')");
                    table.CheckConstraint("ck_conversas_origem", "origem IN ('bolinha', 'erro_na_tela')");
                    table.CheckConstraint("ck_conversas_situacao", "situacao IN ('aberta', 'encerrada', 'aguardando_atendente', 'com_atendente')");
                });

            migrationBuilder.CreateTable(
                name: "mensagens",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    conversa_id = table.Column<long>(type: "bigint", nullable: false),
                    remetente = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    tipo = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    texto = table.Column<string>(type: "text", nullable: false),
                    enviada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    chave_de_envio = table.Column<Guid>(type: "uuid", nullable: true),
                    situacao_da_pergunta = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    pendente_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    processando_desde = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    tentativas = table.Column<int>(type: "integer", nullable: false),
                    pergunta_id = table.Column<long>(type: "bigint", nullable: true),
                    avaliacao = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    avaliada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resultado_ia = table.Column<string>(type: "jsonb", nullable: true),
                    duracao_ms = table.Column<int>(type: "integer", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_mensagens", x => x.id);
                    table.CheckConstraint("ck_mensagens_avaliacao", "avaliacao IS NULL OR avaliacao IN ('ajudou', 'nao_ajudou')");
                    table.CheckConstraint("ck_mensagens_remetente", "remetente IN ('pessoa', 'sidinho', 'sistema', 'atendente')");
                    table.CheckConstraint("ck_mensagens_situacao_da_pergunta", "situacao_da_pergunta IS NULL OR situacao_da_pergunta IN ('pendente', 'respondida', 'falhou')");
                    table.CheckConstraint("ck_mensagens_tipo", "tipo IN ('saudacao', 'pergunta', 'resposta', 'encaminhamento')");
                    table.ForeignKey(
                        name: "fk_mensagens_conversas_conversa_id",
                        column: x => x.conversa_id,
                        principalTable: "conversas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_mensagens_mensagens_pergunta_id",
                        column: x => x.pergunta_id,
                        principalTable: "mensagens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "eventos",
                columns: table => new
                {
                    id = table.Column<long>(type: "bigint", nullable: false)
                        .Annotation("Npgsql:ValueGenerationStrategy", NpgsqlValueGenerationStrategy.IdentityByDefaultColumn),
                    conversa_id = table.Column<long>(type: "bigint", nullable: false),
                    mensagem_id = table.Column<long>(type: "bigint", nullable: true),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    autor = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    dados = table.Column<string>(type: "jsonb", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("pk_eventos", x => x.id);
                    table.CheckConstraint("ck_eventos_autor", "autor IN ('pessoa', 'sidinho', 'sistema', 'usuario_sidim')");
                    table.CheckConstraint("ck_eventos_tipo", "tipo IN ('aberta', 'pergunta_enviada', 'ia_respondeu', 'ia_falhou', 'precisa_de_pessoa', 'avaliada', 'encerrada', 'transferida', 'assumida', 'atendente_respondeu', 'devolvida_ao_sidinho', 'reaberta')");
                    table.ForeignKey(
                        name: "fk_eventos_conversas_conversa_id",
                        column: x => x.conversa_id,
                        principalTable: "conversas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "fk_eventos_mensagens_mensagem_id",
                        column: x => x.mensagem_id,
                        principalTable: "mensagens",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ix_conversas_protocolo",
                table: "conversas",
                column: "protocolo",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ix_conversas_sistema_tenant_id_external_user_id_aberta_em",
                table: "conversas",
                columns: new[] { "sistema", "tenant_id", "external_user_id", "aberta_em" });

            migrationBuilder.CreateIndex(
                name: "ix_conversas_situacao_ultima_mensagem_em",
                table: "conversas",
                columns: new[] { "situacao", "ultima_mensagem_em" });

            migrationBuilder.CreateIndex(
                name: "ix_conversas_uma_aberta_por_pessoa",
                table: "conversas",
                columns: new[] { "sistema", "tenant_id", "external_user_id" },
                unique: true,
                filter: "situacao = 'aberta'");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_conversa_id_em",
                table: "eventos",
                columns: new[] { "conversa_id", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_eventos_mensagem_id",
                table: "eventos",
                column: "mensagem_id");

            migrationBuilder.CreateIndex(
                name: "ix_eventos_tipo_em",
                table: "eventos",
                columns: new[] { "tipo", "em" });

            migrationBuilder.CreateIndex(
                name: "ix_mensagens_conversa_id_chave_de_envio",
                table: "mensagens",
                columns: new[] { "conversa_id", "chave_de_envio" },
                unique: true,
                filter: "chave_de_envio IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ix_mensagens_conversa_id_id",
                table: "mensagens",
                columns: new[] { "conversa_id", "id" });

            migrationBuilder.CreateIndex(
                name: "ix_mensagens_pergunta_id",
                table: "mensagens",
                column: "pergunta_id");

            migrationBuilder.CreateIndex(
                name: "ix_mensagens_perguntas_pendentes",
                table: "mensagens",
                column: "pendente_desde",
                filter: "situacao_da_pergunta = 'pendente'");

            migrationBuilder.CreateIndex(
                name: "ix_mensagens_uma_pendente_por_conversa",
                table: "mensagens",
                column: "conversa_id",
                unique: true,
                filter: "situacao_da_pergunta = 'pendente'");

            // ADR-009: eventos só recebem inclusões. O banco recusa alteração e exclusão, venham de onde vierem.
            migrationBuilder.Sql("""
                CREATE FUNCTION eventos_so_inclusao() RETURNS trigger LANGUAGE plpgsql AS $$
                BEGIN
                  RAISE EXCEPTION 'eventos só recebem inclusões (ADR-009)';
                END;
                $$;

                CREATE TRIGGER eventos_so_inclusao
                  BEFORE UPDATE OR DELETE ON eventos
                  FOR EACH ROW EXECUTE FUNCTION eventos_so_inclusao();

                CREATE TRIGGER eventos_sem_truncate
                  BEFORE TRUNCATE ON eventos
                  FOR EACH STATEMENT EXECUTE FUNCTION eventos_so_inclusao();
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                DROP TRIGGER eventos_sem_truncate ON eventos;
                DROP TRIGGER eventos_so_inclusao ON eventos;
                DROP FUNCTION eventos_so_inclusao();
                """);

            migrationBuilder.DropTable(
                name: "eventos");

            migrationBuilder.DropTable(
                name: "mensagens");

            migrationBuilder.DropTable(
                name: "conversas");

            migrationBuilder.DropSequence(
                name: "conversas_protocolo_seq");
        }
    }
}
