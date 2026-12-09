using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSalesScripts : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "scripts_vendas",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    titulo = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    conteudo = table.Column<string>(type: "character varying(8000)", maxLength: 8000, nullable: false),
                    categoria = table.Column<string>(type: "character varying(60)", maxLength: 60, nullable: false, defaultValue: "General"),
                    contador_uso = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_scripts_vendas", x => x.id);
                    table.CheckConstraint("ck_scripts_vendas_uso_nonnegative", "contador_uso >= 0");
                    table.ForeignKey(
                        name: "FK_scripts_vendas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_scripts_vendas_categoria_contador_uso",
                schema: "comercial",
                table: "scripts_vendas",
                columns: new[] { "categoria", "contador_uso" });

            migrationBuilder.CreateIndex(
                name: "IX_scripts_vendas_usuario_id",
                schema: "comercial",
                table: "scripts_vendas",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "scripts_vendas",
                schema: "comercial");
        }
    }
}
