using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCatalogPricingTiersAndClientFields : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_status",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "arquivado_em",
                schema: "comercial",
                table: "clientes",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nivel_conta",
                schema: "comercial",
                table: "clientes",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "observacoes",
                schema: "comercial",
                table: "clientes",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "produtos_ofertados",
                schema: "comercial",
                table: "clientes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "apresentacao",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "descricao",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "observacao",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "oferta_especial",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "ordem_exibicao",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<decimal>(
                name: "primeira_oferta",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "segunda_oferta",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "unidade_rotulo",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(40)",
                maxLength: 40,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_clientes_arquivado_em",
                schema: "comercial",
                table: "clientes",
                column: "arquivado_em");

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_nivel_conta",
                schema: "comercial",
                table: "clientes",
                sql: "nivel_conta IS NULL OR nivel_conta IN ('Key', 'Medium', 'Unknown')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_status",
                schema: "comercial",
                table: "clientes",
                sql: "status IN ('Lead', 'Customer', 'Paused', 'Inactive')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_oferta_especial",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "oferta_especial IS NULL OR oferta_especial > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_primeira_oferta",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "primeira_oferta IS NULL OR primeira_oferta > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_segunda_oferta",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "segunda_oferta IS NULL OR segunda_oferta > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_clientes_arquivado_em",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_nivel_conta",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_status",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_oferta_especial",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_primeira_oferta",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_segunda_oferta",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "arquivado_em",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "nivel_conta",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "observacoes",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "produtos_ofertados",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "apresentacao",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "descricao",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "observacao",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "oferta_especial",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "ordem_exibicao",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "primeira_oferta",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "segunda_oferta",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "unidade_rotulo",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_status",
                schema: "comercial",
                table: "clientes",
                sql: "status IN ('Lead', 'Customer')");
        }
    }
}
