using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalCommercialTerms : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "condicoes_comerciais",
                schema: "comercial",
                table: "propostas",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "desconto_usd",
                schema: "comercial",
                table: "propostas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<decimal>(
                name: "frete_usd",
                schema: "comercial",
                table: "propostas",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<string>(
                name: "idioma",
                schema: "comercial",
                table: "propostas",
                type: "character varying(2)",
                maxLength: 2,
                nullable: false,
                defaultValue: "PT");

            migrationBuilder.AddColumn<DateOnly>(
                name: "validade_ate",
                schema: "comercial",
                table: "propostas",
                type: "date",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_propostas_desconto_nonnegative",
                schema: "comercial",
                table: "propostas",
                sql: "desconto_usd >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_propostas_frete_nonnegative",
                schema: "comercial",
                table: "propostas",
                sql: "frete_usd >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_propostas_idioma",
                schema: "comercial",
                table: "propostas",
                sql: "idioma IN ('PT', 'EN', 'ES')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_propostas_desconto_nonnegative",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_propostas_frete_nonnegative",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_propostas_idioma",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "condicoes_comerciais",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "desconto_usd",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "frete_usd",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "idioma",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "validade_ate",
                schema: "comercial",
                table: "propostas");
        }
    }
}
