using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUnifiedClientFollowUpAndGamification : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "data_proximo_contato",
                schema: "comercial",
                table: "clientes",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "prioridade",
                schema: "comercial",
                table: "clientes",
                type: "character varying(1)",
                maxLength: 1,
                nullable: false,
                defaultValue: "C");

            migrationBuilder.AddColumn<string>(
                name: "produtos_trabalhados",
                schema: "comercial",
                table: "clientes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "proxima_acao",
                schema: "comercial",
                table: "clientes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "recompensas_comerciais",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    descricao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    xp_necessario = table.Column<int>(type: "integer", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_recompensas_comerciais", x => x.id);
                    table.CheckConstraint("ck_recompensas_xp_positivo", "xp_necessario > 0");
                });

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_prioridade",
                schema: "comercial",
                table: "clientes",
                sql: "prioridade IN ('A', 'B', 'C', 'D', 'E')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "recompensas_comerciais",
                schema: "comercial");

            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_prioridade",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "data_proximo_contato",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "prioridade",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "produtos_trabalhados",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.DropColumn(
                name: "proxima_acao",
                schema: "comercial",
                table: "clientes");
        }
    }
}
