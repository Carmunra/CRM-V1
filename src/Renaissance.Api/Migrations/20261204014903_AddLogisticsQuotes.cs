using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLogisticsQuotes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cotacoes_prazo",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_revisao = table.Column<int>(type: "integer", nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    solicitado_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pais_destino = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    modal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    motivo_gatilho = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    observacoes_vendedor = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    itens_snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    prazo_estimado_dias = table.Column<int>(type: "integer", nullable: true),
                    frete_estimado_usd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: true),
                    observacoes_logistica = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    respondido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    respondido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cotacoes_prazo", x => x.id);
                    table.CheckConstraint("ck_cotacoes_prazo_dias", "prazo_estimado_dias IS NULL OR prazo_estimado_dias > 0");
                    table.CheckConstraint("ck_cotacoes_prazo_frete", "frete_estimado_usd IS NULL OR frete_estimado_usd >= 0");
                    table.CheckConstraint("ck_cotacoes_prazo_modal", "modal IN ('Air', 'Sea', 'Road', 'Courier')");
                    table.CheckConstraint("ck_cotacoes_prazo_motivo", "motivo_gatilho IN ('OutOfStock', 'SpecialFreight', 'Both')");
                    table.CheckConstraint("ck_cotacoes_prazo_pais", "length(pais_destino) = 2");
                    table.CheckConstraint("ck_cotacoes_prazo_status", "status IN ('Pending', 'Answered', 'Cancelled')");
                    table.ForeignKey(
                        name: "FK_cotacoes_prazo_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cotacoes_prazo_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cotacoes_prazo_propostas_proposta_id",
                        column: x => x.proposta_id,
                        principalSchema: "comercial",
                        principalTable: "propostas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cotacoes_prazo_usuarios_respondido_por_id",
                        column: x => x.respondido_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cotacoes_prazo_usuarios_solicitado_por_id",
                        column: x => x.solicitado_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_cliente_id",
                schema: "logistica",
                table: "cotacoes_prazo",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_oportunidade_id",
                schema: "logistica",
                table: "cotacoes_prazo",
                column: "oportunidade_id");

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_proposta_id_criado_em",
                schema: "logistica",
                table: "cotacoes_prazo",
                columns: new[] { "proposta_id", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_respondido_por_id",
                schema: "logistica",
                table: "cotacoes_prazo",
                column: "respondido_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_solicitado_por_id",
                schema: "logistica",
                table: "cotacoes_prazo",
                column: "solicitado_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_cotacoes_prazo_status_criado_em",
                schema: "logistica",
                table: "cotacoes_prazo",
                columns: new[] { "status", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ux_cotacoes_prazo_proposta_pendente",
                schema: "logistica",
                table: "cotacoes_prazo",
                column: "proposta_id",
                unique: true,
                filter: "status = 'Pending'");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cotacoes_prazo",
                schema: "logistica");
        }
    }
}
