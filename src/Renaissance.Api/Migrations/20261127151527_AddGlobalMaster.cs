using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddGlobalMaster : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "master_global",
                schema: "core",
                table: "usuarios",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "ux_usuarios_master_global",
                schema: "core",
                table: "usuarios",
                column: "master_global",
                unique: true,
                filter: "master_global = TRUE");

            migrationBuilder.Sql("""
                UPDATE core.usuarios
                SET master_global = TRUE
                WHERE id = (
                    SELECT id
                    FROM core.usuarios
                    WHERE departamento = 'ADM' AND perfil = 'ADMINISTRATIVO'
                    ORDER BY criado_em, id
                    LIMIT 1
                )
                AND NOT EXISTS (
                    SELECT 1 FROM core.usuarios WHERE master_global = TRUE
                );
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "ux_usuarios_master_global",
                schema: "core",
                table: "usuarios");

            migrationBuilder.DropColumn(
                name: "master_global",
                schema: "core",
                table: "usuarios");
        }
    }
}
