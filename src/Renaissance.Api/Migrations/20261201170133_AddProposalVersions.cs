using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalVersions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "proposta_versoes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_versao = table.Column<int>(type: "integer", nullable: false),
                    codigo_publico = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false),
                    revisao_rascunho = table.Column<int>(type: "integer", nullable: false),
                    chave_idempotencia = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    moeda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    idioma = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    subtotal = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    desconto_usd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    frete_usd = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    emitida_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    emitida_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposta_versoes", x => x.id);
                    table.CheckConstraint("ck_proposta_versoes_desconto", "desconto_usd >= 0");
                    table.CheckConstraint("ck_proposta_versoes_frete", "frete_usd >= 0");
                    table.CheckConstraint("ck_proposta_versoes_idioma", "idioma IN ('PT', 'EN', 'ES')");
                    table.CheckConstraint("ck_proposta_versoes_moeda", "moeda = 'USD'");
                    table.CheckConstraint("ck_proposta_versoes_numero", "numero_versao > 0");
                    table.CheckConstraint("ck_proposta_versoes_subtotal", "subtotal > 0");
                    table.CheckConstraint("ck_proposta_versoes_total", "total >= 0");
                    table.ForeignKey(
                        name: "FK_proposta_versoes_propostas_proposta_id",
                        column: x => x.proposta_id,
                        principalSchema: "comercial",
                        principalTable: "propostas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_proposta_versoes_usuarios_emitida_por_id",
                        column: x => x.emitida_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_versoes_emitida_por_id",
                schema: "comercial",
                table: "proposta_versoes",
                column: "emitida_por_id");

            migrationBuilder.CreateIndex(
                name: "ux_proposta_versoes_codigo_publico",
                schema: "comercial",
                table: "proposta_versoes",
                column: "codigo_publico",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "ux_proposta_versoes_idempotencia",
                schema: "comercial",
                table: "proposta_versoes",
                columns: new[] { "proposta_id", "chave_idempotencia" },
                unique: true,
                filter: "chave_idempotencia IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "ux_proposta_versoes_proposta_numero",
                schema: "comercial",
                table: "proposta_versoes",
                columns: new[] { "proposta_id", "numero_versao" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposta_versoes",
                schema: "comercial");
        }
    }
}
