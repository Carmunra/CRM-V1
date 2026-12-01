using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSecurityHardening : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "bloqueado_ate",
                schema: "core",
                table: "usuarios",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "carimbo_seguranca",
                schema: "core",
                table: "usuarios",
                type: "character varying(64)",
                maxLength: 64,
                nullable: false,
                defaultValue: "");

            migrationBuilder.Sql(
                "UPDATE core.usuarios SET carimbo_seguranca = replace(gen_random_uuid()::text, '-', '') WHERE carimbo_seguranca = '';");

            migrationBuilder.AddColumn<int>(
                name: "tentativas_login_falhas",
                schema: "core",
                table: "usuarios",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.CreateTable(
                name: "chaves_protecao_dados",
                schema: "core",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    xml = table.Column<string>(type: "text", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_chaves_protecao_dados", x => x.id);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "chaves_protecao_dados",
                schema: "core");

            migrationBuilder.DropColumn(
                name: "bloqueado_ate",
                schema: "core",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "carimbo_seguranca",
                schema: "core",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "tentativas_login_falhas",
                schema: "core",
                table: "usuarios");
        }
    }
}
