using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddFreeItemProposals : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "propostas",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vendedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    moeda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_propostas", x => x.id);
                    table.CheckConstraint("ck_propostas_moeda_usd", "moeda = 'USD'");
                    table.ForeignKey(
                        name: "FK_propostas_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_propostas_usuarios_vendedor_id",
                        column: x => x.vendedor_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "proposta_itens",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_id = table.Column<Guid>(type: "uuid", nullable: false),
                    descricao = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    quantidade = table.Column<int>(type: "integer", nullable: false),
                    preco_unitario = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    posicao = table.Column<int>(type: "integer", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_proposta_itens", x => x.id);
                    table.CheckConstraint("ck_proposta_itens_preco", "preco_unitario > 0");
                    table.CheckConstraint("ck_proposta_itens_quantidade", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_proposta_itens_propostas_proposta_id",
                        column: x => x.proposta_id,
                        principalSchema: "comercial",
                        principalTable: "propostas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });

            migrationBuilder.CreateIndex(
                name: "IX_proposta_itens_proposta_id",
                schema: "comercial",
                table: "proposta_itens",
                column: "proposta_id");

            migrationBuilder.CreateIndex(
                name: "IX_propostas_oportunidade_id",
                schema: "comercial",
                table: "propostas",
                column: "oportunidade_id");

            migrationBuilder.CreateIndex(
                name: "IX_propostas_vendedor_id",
                schema: "comercial",
                table: "propostas",
                column: "vendedor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "proposta_itens",
                schema: "comercial");

            migrationBuilder.DropTable(
                name: "propostas",
                schema: "comercial");
        }
    }
}
