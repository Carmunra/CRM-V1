using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOpportunityStageEvents : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "oportunidade_etapas",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    etapa_anterior = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    etapa_nova = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocorrido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_oportunidade_etapas", x => x.id);
                    table.ForeignKey(
                        name: "FK_oportunidade_etapas_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_oportunidade_etapas_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidade_etapas_oportunidade_id_ocorrido_em",
                schema: "comercial",
                table: "oportunidade_etapas",
                columns: new[] { "oportunidade_id", "ocorrido_em" });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidade_etapas_usuario_id",
                schema: "comercial",
                table: "oportunidade_etapas",
                column: "usuario_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "oportunidade_etapas",
                schema: "comercial");
        }
    }
}
