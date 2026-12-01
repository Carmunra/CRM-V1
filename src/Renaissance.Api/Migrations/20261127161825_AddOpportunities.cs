using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOpportunities : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "oportunidades",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vendedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    pais_destino = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    etapa = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false, defaultValue: "Prospecting"),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_oportunidades", x => x.id);
                    table.CheckConstraint("ck_oportunidades_etapa", "etapa IN ('Prospecting', 'Outreach', 'Conversation', 'ProposalSent', 'Negotiation', 'Won', 'Paused', 'Closed')");
                    table.ForeignKey(
                        name: "FK_oportunidades_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_oportunidades_usuarios_vendedor_id",
                        column: x => x.vendedor_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidades_cliente_id",
                schema: "comercial",
                table: "oportunidades",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_oportunidades_etapa_criado_em",
                schema: "comercial",
                table: "oportunidades",
                columns: new[] { "etapa", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidades_vendedor_id",
                schema: "comercial",
                table: "oportunidades",
                column: "vendedor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "oportunidades",
                schema: "comercial");
        }
    }
}
