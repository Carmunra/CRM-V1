using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddWhatsAppAutomationAndOrders : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "configuracao_whatsapp",
                schema: "core",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ativo = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    telefone_destino = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: true),
                    enviar_ao_gerar_pedido = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    enviar_resumo_diario = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    hora_resumo = table.Column<int>(type: "integer", nullable: false, defaultValue: 8),
                    minuto_resumo = table.Column<int>(type: "integer", nullable: false, defaultValue: 30),
                    fuso_horario = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false, defaultValue: "America/Sao_Paulo"),
                    ultimo_resumo_enviado_em = table.Column<DateOnly>(type: "date", nullable: true),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_configuracao_whatsapp", x => x.id);
                    table.CheckConstraint("ck_whatsapp_hora", "hora_resumo >= 0 AND hora_resumo <= 23");
                    table.CheckConstraint("ck_whatsapp_minuto", "minuto_resumo >= 0 AND minuto_resumo <= 59");
                });

            migrationBuilder.CreateTable(
                name: "pedidos",
                schema: "comercial",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_pedido = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    oportunidade_id = table.Column<Guid>(type: "uuid", nullable: false),
                    proposta_versao_id = table.Column<Guid>(type: "uuid", nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    vendedor_id = table.Column<Guid>(type: "uuid", nullable: false),
                    total = table.Column<decimal>(type: "numeric(18,2)", precision: 18, scale: 2, nullable: false),
                    moeda = table.Column<string>(type: "character varying(3)", maxLength: 3, nullable: false),
                    observacoes = table.Column<string>(type: "character varying(1000)", maxLength: 1000, nullable: true),
                    whatsapp_enviado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    whatsapp_status = table.Column<string>(type: "character varying(200)", maxLength: 200, nullable: true),
                    criado_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_pedidos", x => x.id);
                    table.CheckConstraint("ck_pedidos_total_nonnegative", "total >= 0");
                    table.ForeignKey(
                        name: "FK_pedidos_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_oportunidades_oportunidade_id",
                        column: x => x.oportunidade_id,
                        principalSchema: "comercial",
                        principalTable: "oportunidades",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_proposta_versoes_proposta_versao_id",
                        column: x => x.proposta_versao_id,
                        principalSchema: "comercial",
                        principalTable: "proposta_versoes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_usuarios_criado_por_id",
                        column: x => x.criado_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_pedidos_usuarios_vendedor_id",
                        column: x => x.vendedor_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_cliente_id",
                schema: "comercial",
                table: "pedidos",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_criado_por_id",
                schema: "comercial",
                table: "pedidos",
                column: "criado_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_oportunidade_id",
                schema: "comercial",
                table: "pedidos",
                column: "oportunidade_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_proposta_versao_id",
                schema: "comercial",
                table: "pedidos",
                column: "proposta_versao_id");

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_vendedor_id",
                schema: "comercial",
                table: "pedidos",
                column: "vendedor_id");

            migrationBuilder.CreateIndex(
                name: "ux_pedidos_numero",
                schema: "comercial",
                table: "pedidos",
                column: "numero_pedido",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "configuracao_whatsapp",
                schema: "core");

            migrationBuilder.DropTable(
                name: "pedidos",
                schema: "comercial");
        }
    }
}
