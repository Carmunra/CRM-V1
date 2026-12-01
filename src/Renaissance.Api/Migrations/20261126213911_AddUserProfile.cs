using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddUserProfile : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "perfil",
                schema: "core",
                table: "usuarios",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "COMERCIAL");

            migrationBuilder.Sql("""
                UPDATE core.usuarios
                SET departamento = CASE UPPER(BTRIM(departamento))
                    WHEN 'COMERCIAL' THEN 'VENDAS'
                    WHEN 'ADMINISTRATIVO' THEN 'ADM'
                    WHEN 'ADMINISTRATIVO/DIRETORIA' THEN 'ADM'
                    ELSE UPPER(BTRIM(departamento))
                END;

                UPDATE core.usuarios
                SET perfil = CASE WHEN departamento = 'ADM' THEN 'ADMINISTRATIVO' ELSE 'COMERCIAL' END;
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "perfil",
                schema: "core",
                table: "usuarios");
        }
    }
}
