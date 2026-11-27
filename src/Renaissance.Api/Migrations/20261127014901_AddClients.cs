using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddClients : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "comercial");

            migrationBuilder.CreateTable(
                name: "clientes",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    nome_empresa = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: false),
                    pais = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    tax_id = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: true),
                    endereco_faturamento = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    endereco_entrega_padrao = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    contato_nome = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: false),
                    contato_email = table.Column<string>(type: "character varying(254)", maxLength: 254, nullable: false),
                    contato_telefone = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    instagram = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    site = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: false),
                    seguidores_instagram = table.Column<long>(type: "bigint", nullable: false),
                    seguidores_atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    tipo_fornecedor = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    status = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false, defaultValue: "Lead"),
                    vendedor_responsavel_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_clientes", x => x.id);
                    table.CheckConstraint("ck_clientes_seguidores_instagram_nonnegative", "seguidores_instagram >= 0");
                    table.CheckConstraint("ck_clientes_status", "status IN ('Lead', 'Customer')");
                    table.CheckConstraint("ck_clientes_tipo_fornecedor", "tipo_fornecedor IN ('Clinic', 'Pharmacy', 'Wholesaler', 'Distributor', 'Reseller')");
                    table.ForeignKey(
                        name: "FK_clientes_usuarios_vendedor_responsavel_id",
                        column: x => x.vendedor_responsavel_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_clientes_nome_empresa",
                schema: "comercial",
                table: "clientes",
                column: "nome_empresa");

            migrationBuilder.CreateIndex(
                name: "IX_clientes_status",
                schema: "comercial",
                table: "clientes",
                column: "status");

            migrationBuilder.CreateIndex(
                name: "IX_clientes_vendedor_responsavel_id",
                schema: "comercial",
                table: "clientes",
                column: "vendedor_responsavel_id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "clientes",
                schema: "comercial");
        }
    }
}
