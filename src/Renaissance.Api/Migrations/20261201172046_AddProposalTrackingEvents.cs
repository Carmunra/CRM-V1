using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalTrackingEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proposta_eventos",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_versao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo_evento = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    canal_contato = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    resultado_comercial = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    observacao = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocorrido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposta_eventos", x => x.id);
                    table.CheckConstraint("ck_proposta_eventos_canal", "canal_contato IS NULL OR canal_contato IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                    table.CheckConstraint("ck_proposta_eventos_outcome_data", "tipo_evento <> 'OutcomeRecorded' OR resultado_comercial IS NOT NULL");
                    table.CheckConstraint("ck_proposta_eventos_resultado", "resultado_comercial IS NULL OR resultado_comercial IN ('Pending', 'Accepted', 'Rejected')");
                    table.CheckConstraint("ck_proposta_eventos_sent_data", "tipo_evento <> 'Sent' OR (canal_contato IS NOT NULL AND enviado_em IS NOT NULL)");
                    table.CheckConstraint("ck_proposta_eventos_tipo", "tipo_evento IN ('Sent', 'OutcomeRecorded')");
                    table.ForeignKey(
                        name: "FK_proposta_eventos_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposta_eventos_proposta_versoes_proposta_versao_id",
                        column: x => x.proposta_versao_id,
                        principalSchema: "comercial",
                        principalTable: "proposta_versoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposta_eventos_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_eventos_oportunidade_id_ocorrido_em",
                schema: "comercial",
                table: "proposta_eventos",
                columns: new[] { "oportunidade_id", "ocorrido_em" });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_eventos_proposta_versao_id_ocorrido_em",
                schema: "comercial",
                table: "proposta_eventos",
                columns: new[] { "proposta_versao_id", "ocorrido_em" });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_eventos_usuario_id",
                schema: "comercial",
                table: "proposta_eventos",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposta_eventos",
                schema: "comercial");
        }
    }
}
