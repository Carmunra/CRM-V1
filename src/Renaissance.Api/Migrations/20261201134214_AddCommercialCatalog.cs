using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddCommercialCatalog : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "catalogo_produtos",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome = table.Column<string>(type: "character varying(240)", maxLength: 240, nullable: false),
                    preco_referencia = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    preco_minimo = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_catalogo_produtos", x => x.id);
                    table.CheckConstraint("ck_catalogo_produtos_piso_menor_ou_igual_referencia", "preco_minimo <= preco_referencia");
                    table.CheckConstraint("ck_catalogo_produtos_preco_minimo", "preco_minimo > 0");
                    table.CheckConstraint("ck_catalogo_produtos_preco_referencia", "preco_referencia > 0");
                });

            migrationBuilder.CreateIndex(
                name: "IX_catalogo_produtos_nome",
                schema: "comercial",
                table: "catalogo_produtos",
                column: "nome");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "catalogo_produtos",
                schema: "comercial");
        }
    }
}
