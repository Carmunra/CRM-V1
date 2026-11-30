using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOpportunityInteractions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "oportunidade_interacoes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vendedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    canal_contato = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    etapa_no_momento = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    feedback_texto = table.Column<string>(type: "character varying(4000)", maxLength: 4000, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_oportunidade_interacoes", x => x.id);
                    table.CheckConstraint("ck_oportunidade_interacoes_canal", "canal_contato IN ('Email', 'Phone', 'WhatsApp', 'LinkedIn', 'Meeting', 'Other')");
                    table.CheckConstraint("ck_oportunidade_interacoes_feedback", "length(trim(feedback_texto)) > 0");
                    table.ForeignKey(
                        name: "FK_oportunidade_interacoes_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_oportunidade_interacoes_usuarios_vendedor_id",
                        column: x => x.vendedor_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidade_interacoes_oportunidade_id_criado_em_id",
                schema: "comercial",
                table: "oportunidade_interacoes",
                columns: new[] { "oportunidade_id", "criado_em", "id" });

            migrationBuilder.CreateIndex(
                name: "IX_oportunidade_interacoes_vendedor_id",
                schema: "comercial",
                table: "oportunidade_interacoes",
                column: "vendedor_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "oportunidade_interacoes",
                schema: "comercial");
        }
    }
}
