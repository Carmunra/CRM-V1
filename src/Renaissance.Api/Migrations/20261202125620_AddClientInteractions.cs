using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddClientInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "cliente_interacoes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canal = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    data_contato = table.Column<DateOnly>(type: "date", nullable: false),
                    texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cliente_interacoes", x => x.id);
                    table.CheckConstraint("ck_cliente_interacoes_canal", "canal IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                    table.CheckConstraint("ck_cliente_interacoes_texto", "length(trim(texto)) > 0");
                    table.ForeignKey(
                        name: "FK_cliente_interacoes_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_cliente_interacoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_cliente_interacoes_cliente_id_data_contato_criado_em",
                schema: "comercial",
                table: "cliente_interacoes",
                columns: new[] { "cliente_id", "data_contato", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_cliente_interacoes_usuario_id",
                schema: "comercial",
                table: "cliente_interacoes",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "cliente_interacoes",
                schema: "comercial");
        }
    }
}
