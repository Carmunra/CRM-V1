using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddSellerSettings : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "metas_vendedor",
                schema: "core",
                columns: table => new
                {
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome_exibicao = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    departamento_exibicao = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    meta_novos_contatos_dia = table.Column<int>(type: "integer", nullable: false, defaultValue: 10),
                    horizonte_followup_dias = table.Column<int>(type: "integer", nullable: false, defaultValue: 7),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_metas_vendedor", x => x.usuario_id);
                    table.CheckConstraint("ck_metas_vendedor_contatos_dia", "meta_novos_contatos_dia > 0");
                    table.CheckConstraint("ck_metas_vendedor_horizonte", "horizonte_followup_dias >= 1 AND horizonte_followup_dias <= 90");
                    table.ForeignKey(
                        name: "FK_metas_vendedor_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Cascade);
                });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "metas_vendedor",
                schema: "core");
        }
    }
}
