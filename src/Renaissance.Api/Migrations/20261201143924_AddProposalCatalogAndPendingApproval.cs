using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalCatalogAndPendingApproval : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "aprovacao_pendente",
                schema: "comercial",
                table: "propostas",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<Guid>(
                name: "catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "preco_minimo_avaliado",
                schema: "comercial",
                table: "proposta_itens",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_proposta_itens_catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens",
                column: "catalogo_produto_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposta_itens_catalogo_piso",
                schema: "comercial",
                table: "proposta_itens",
                sql: "(catalogo_produto_id IS NULL AND preco_minimo_avaliado IS NULL) OR (catalogo_produto_id IS NOT NULL AND preco_minimo_avaliado IS NOT NULL)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_proposta_itens_preco_minimo",
                schema: "comercial",
                table: "proposta_itens",
                sql: "preco_minimo_avaliado IS NULL OR preco_minimo_avaliado > 0");

            migrationBuilder.AddForeignKey(
                name: "FK_proposta_itens_catalogo_produtos_catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens",
                column: "catalogo_produto_id",
                principalSchema: "comercial",
                principalTable: "catalogo_produtos",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_proposta_itens_catalogo_produtos_catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens");

            migrationBuilder.DropIndex(
                name: "IX_proposta_itens_catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens");

            migrationBuilder.DropCheckConstraint(
                name: "ck_proposta_itens_catalogo_piso",
                schema: "comercial",
                table: "proposta_itens");

            migrationBuilder.DropCheckConstraint(
                name: "ck_proposta_itens_preco_minimo",
                schema: "comercial",
                table: "proposta_itens");

            migrationBuilder.DropColumn(
                name: "aprovacao_pendente",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "catalogo_produto_id",
                schema: "comercial",
                table: "proposta_itens");

            migrationBuilder.DropColumn(
                name: "preco_minimo_avaliado",
                schema: "comercial",
                table: "proposta_itens");
        }
    }
}
