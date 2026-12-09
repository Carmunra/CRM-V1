using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCommercialReports : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "relatorios",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    titulo = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    preparado_por = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    departamento = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    data_relatorio = table.Column<DateOnly>(type: "date", nullable: false),
                    periodo_fim = table.Column<DateOnly>(type: "date", nullable: true),
                    conteudo = table.Column<string>(type: "text", nullable: false),
                    arquivado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_relatorios", x => x.id);
                    table.CheckConstraint("ck_relatorios_tipo", "tipo IN ('Daily', 'Weekly', 'Executive', 'Salesperson', 'Visit')");
                    table.ForeignKey(
                        name: "FK_relatorios_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "relatorio_revisoes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    relatorio_id = table.Column<Guid>(type: "uuid", nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    salvo_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    snapshot = table.Column<string>(type: "text", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_relatorio_revisoes", x => x.id);
                    table.ForeignKey(
                        name: "FK_relatorio_revisoes_relatorios_relatorio_id",
                        column: x => x.relatorio_id,
                        principalSchema: "comercial",
                        principalTable: "relatorios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_relatorio_revisoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_relatorio_revisoes_relatorio_id_salvo_em",
                schema: "comercial",
                table: "relatorio_revisoes",
                columns: new[] { "relatorio_id", "salvo_em" });

            migrationBuilder.CreateIndex(
                name: "IX_relatorio_revisoes_usuario_id",
                schema: "comercial",
                table: "relatorio_revisoes",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "IX_relatorios_usuario_id_data_relatorio",
                schema: "comercial",
                table: "relatorios",
                columns: new[] { "usuario_id", "data_relatorio" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "relatorio_revisoes",
                schema: "comercial");

            migrationBuilder.DropTable(
                name: "relatorios",
                schema: "comercial");
        }
    }
}
