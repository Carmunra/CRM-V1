using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLogisticsOrdersAndPaymentGate : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "pagamento_confirmado_em",
                schema: "comercial",
                table: "pedidos",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "referencia_pagamento",
                schema: "comercial",
                table: "pedidos",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_pagamento",
                schema: "comercial",
                table: "pedidos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "Pending");

            migrationBuilder.AddColumn<decimal>(
                name: "valor_pago_recebido",
                schema: "comercial",
                table: "pedidos",
                type: "numeric(18,2)",
                precision: 18,
                scale: 2,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "ordens_logisticas",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pedido_id = table.Column<Guid>(type: "uuid", nullable: false),
                    numero_pedido = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    cliente_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    pais_destino = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true),
                    endereco_entrega = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    itens_snapshot_json = table.Column<string>(type: "jsonb", nullable: false),
                    transportadora_nome = table.Column<string>(type: "character varying(160)", maxLength: 160, nullable: true),
                    codigo_rastreio_awb_bl = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    modal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    separacao_iniciada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    separacao_iniciada_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_expedicao = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    previsao_entrega = table.Column<DateOnly>(type: "date", nullable: true),
                    expedido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    data_entrega_real = table.Column<DateOnly>(type: "date", nullable: true),
                    comprovante_pod_referencia = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    entregue_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    revisao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ordens_logisticas", x => x.id);
                    table.CheckConstraint("ck_ordens_logisticas_modal", "modal IS NULL OR modal IN ('Air', 'Sea', 'Road', 'Courier')");
                    table.CheckConstraint("ck_ordens_logisticas_status", "status IN ('AwaitingSeparation', 'InSeparation', 'Shipped', 'DeliveryIssue', 'Delivered')");
                    table.ForeignKey(
                        name: "FK_ordens_logisticas_clientes_cliente_id",
                        column: x => x.cliente_id,
                        principalSchema: "comercial",
                        principalTable: "clientes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordens_logisticas_pedidos_pedido_id",
                        column: x => x.pedido_id,
                        principalSchema: "comercial",
                        principalTable: "pedidos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordens_logisticas_usuarios_entregue_por_id",
                        column: x => x.entregue_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordens_logisticas_usuarios_expedido_por_id",
                        column: x => x.expedido_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordens_logisticas_usuarios_separacao_iniciada_por_id",
                        column: x => x.separacao_iniciada_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ocorrencias_logisticas",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordem_logistica_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    descricao = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    plano_acao = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: false),
                    resolvido = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    resolucao_notas = table.Column<string>(type: "character varying(2000)", maxLength: 2000, nullable: true),
                    resolvido_por_id = table.Column<Guid>(type: "uuid", nullable: true),
                    resolvido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                    criado_por_id = table.Column<Guid>(type: "uuid", nullable: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ocorrencias_logisticas", x => x.id);
                    table.CheckConstraint("ck_ocorrencias_logisticas_desc", "length(trim(descricao)) > 0");
                    table.CheckConstraint("ck_ocorrencias_logisticas_plano", "length(trim(plano_acao)) > 0");
                    table.CheckConstraint("ck_ocorrencias_logisticas_tipo", "tipo IN ('CustomsHold', 'ShipmentDelay', 'Documentation', 'DamageOrLoss')");
                    table.ForeignKey(
                        name: "FK_ocorrencias_logisticas_ordens_logisticas_ordem_logistica_id",
                        column: x => x.ordem_logistica_id,
                        principalSchema: "logistica",
                        principalTable: "ordens_logisticas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ocorrencias_logisticas_usuarios_criado_por_id",
                        column: x => x.criado_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ocorrencias_logisticas_usuarios_resolvido_por_id",
                        column: x => x.resolvido_por_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "ordem_reservas",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    ordem_logistica_id = table.Column<Guid>(type: "uuid", nullable: false),
                    produto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    quantidade = table.Column<int>(type: "integer", nullable: false),
                    baixada = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    baixada_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ordem_reservas", x => x.id);
                    table.CheckConstraint("ck_ordem_reservas_qtd", "quantidade > 0");
                    table.ForeignKey(
                        name: "FK_ordem_reservas_catalogo_produtos_produto_id",
                        column: x => x.produto_id,
                        principalSchema: "comercial",
                        principalTable: "catalogo_produtos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordem_reservas_estoque_lotes_lote_id",
                        column: x => x.lote_id,
                        principalSchema: "logistica",
                        principalTable: "estoque_lotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_ordem_reservas_ordens_logisticas_ordem_logistica_id",
                        column: x => x.ordem_logistica_id,
                        principalSchema: "logistica",
                        principalTable: "ordens_logisticas",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pedidos_pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos",
                column: "pagamento_confirmado_por_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pedidos_status_pagamento",
                schema: "comercial",
                table: "pedidos",
                sql: "status_pagamento IN ('Pending', 'Confirmed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_pedidos_valor_pago",
                schema: "comercial",
                table: "pedidos",
                sql: "valor_pago_recebido IS NULL OR valor_pago_recebido > 0");

            migrationBuilder.CreateIndex(
                name: "IX_ocorrencias_logisticas_criado_por_id",
                schema: "logistica",
                table: "ocorrencias_logisticas",
                column: "criado_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ocorrencias_logisticas_ordem_logistica_id_resolvido_criado_~",
                schema: "logistica",
                table: "ocorrencias_logisticas",
                columns: new[] { "ordem_logistica_id", "resolvido", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "IX_ocorrencias_logisticas_resolvido_por_id",
                schema: "logistica",
                table: "ocorrencias_logisticas",
                column: "resolvido_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordem_reservas_lote_id",
                schema: "logistica",
                table: "ordem_reservas",
                column: "lote_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordem_reservas_ordem_logistica_id",
                schema: "logistica",
                table: "ordem_reservas",
                column: "ordem_logistica_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordem_reservas_produto_id",
                schema: "logistica",
                table: "ordem_reservas",
                column: "produto_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordens_logisticas_cliente_id",
                schema: "logistica",
                table: "ordens_logisticas",
                column: "cliente_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordens_logisticas_entregue_por_id",
                schema: "logistica",
                table: "ordens_logisticas",
                column: "entregue_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordens_logisticas_expedido_por_id",
                schema: "logistica",
                table: "ordens_logisticas",
                column: "expedido_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordens_logisticas_separacao_iniciada_por_id",
                schema: "logistica",
                table: "ordens_logisticas",
                column: "separacao_iniciada_por_id");

            migrationBuilder.CreateIndex(
                name: "IX_ordens_logisticas_status_criado_em",
                schema: "logistica",
                table: "ordens_logisticas",
                columns: new[] { "status", "criado_em" });

            migrationBuilder.CreateIndex(
                name: "ux_ordens_logisticas_pedido",
                schema: "logistica",
                table: "ordens_logisticas",
                column: "pedido_id",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_pedidos_usuarios_pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos",
                column: "pagamento_confirmado_por_id",
                principalSchema: "core",
                principalTable: "usuarios",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_pedidos_usuarios_pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropTable(
                name: "ocorrencias_logisticas",
                schema: "logistica");

            migrationBuilder.DropTable(
                name: "ordem_reservas",
                schema: "logistica");

            migrationBuilder.DropTable(
                name: "ordens_logisticas",
                schema: "logistica");

            migrationBuilder.DropIndex(
                name: "IX_pedidos_pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pedidos_status_pagamento",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_pedidos_valor_pago",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "pagamento_confirmado_em",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "pagamento_confirmado_por_id",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "referencia_pagamento",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "status_pagamento",
                schema: "comercial",
                table: "pedidos");

            migrationBuilder.DropColumn(
                name: "valor_pago_recebido",
                schema: "comercial",
                table: "pedidos");
        }
    }
}
