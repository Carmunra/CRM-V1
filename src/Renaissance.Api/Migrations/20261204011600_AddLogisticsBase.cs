using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddLogisticsBase : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.EnsureSchema(
                name: "logistica");

            migrationBuilder.AddColumn<bool>(
                name: "ativo",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<decimal>(
                name: "caixa_altura_cm",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "caixa_comprimento_cm",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "caixa_largura_cm",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(10,2)",
                precision: 10,
                scale: 2,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "caixa_peso_bruto_kg",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "categoria",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "descricao_internacional",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(400)",
                maxLength: 400,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "ncm",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "peso_liquido_unit_g",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "numeric(12,3)",
                precision: 12,
                scale: 3,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "sku",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "character varying(60)",
                maxLength: 60,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "unidades_por_caixa",
                schema: "comercial",
                table: "catalogo_produtos",
                type: "integer",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "estoque_lotes",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    produto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote = table.Column<string>(type: "character varying(80)", maxLength: 80, nullable: false),
                    data_validade = table.Column<DateOnly>(type: "date", nullable: true),
                    quantidade_fisica = table.Column<int>(type: "integer", nullable: false),
                    quantidade_reservada = table.Column<int>(type: "integer", nullable: false, defaultValue: 0),
                    revisao = table.Column<int>(type: "integer", nullable: false, defaultValue: 1),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estoque_lotes", x => x.id);
                    table.CheckConstraint("ck_estoque_lotes_fisica", "quantidade_fisica >= 0");
                    table.CheckConstraint("ck_estoque_lotes_lote", "length(trim(lote)) > 0");
                    table.CheckConstraint("ck_estoque_lotes_reservada", "quantidade_reservada >= 0 AND quantidade_reservada <= quantidade_fisica");
                    table.ForeignKey(
                        name: "FK_estoque_lotes_catalogo_produtos_produto_id",
                        column: x => x.produto_id,
                        principalSchema: "comercial",
                        principalTable: "catalogo_produtos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "prazos_padronizados",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    pais_destino = table.Column<string>(type: "character varying(2)", maxLength: 2, nullable: false),
                    modal = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: false),
                    dias_uteis_estimados = table.Column<int>(type: "integer", nullable: false),
                    observacoes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    criado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                    atualizado_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_prazos_padronizados", x => x.id);
                    table.CheckConstraint("ck_prazos_padronizados_dias", "dias_uteis_estimados > 0");
                    table.CheckConstraint("ck_prazos_padronizados_modal", "modal IN ('Air', 'Sea', 'Road', 'Courier')");
                    table.CheckConstraint("ck_prazos_padronizados_pais", "length(pais_destino) = 2");
                });

            migrationBuilder.CreateTable(
                name: "estoque_movimentacoes",
                schema: "logistica",
                columns: table => new
                {
                    id = table.Column<Guid>(type: "uuid", nullable: false),
                    lote_id = table.Column<Guid>(type: "uuid", nullable: false),
                    produto_id = table.Column<Guid>(type: "uuid", nullable: false),
                    tipo = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    quantidade_delta = table.Column<int>(type: "integer", nullable: false),
                    quantidade_anterior = table.Column<int>(type: "integer", nullable: false),
                    quantidade_nova = table.Column<int>(type: "integer", nullable: false),
                    motivo = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    referencia_externa = table.Column<string>(type: "character varying(120)", maxLength: 120, nullable: true),
                    usuario_id = table.Column<Guid>(type: "uuid", nullable: false),
                    ocorrido_em = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_estoque_movimentacoes", x => x.id);
                    table.CheckConstraint("ck_estoque_movimentacoes_motivo", "length(trim(motivo)) > 0");
                    table.CheckConstraint("ck_estoque_movimentacoes_qtd_anterior", "quantidade_anterior >= 0");
                    table.CheckConstraint("ck_estoque_movimentacoes_qtd_nova", "quantidade_nova >= 0");
                    table.CheckConstraint("ck_estoque_movimentacoes_tipo", "tipo IN ('Inbound', 'Outbound', 'Adjustment', 'Reservation', 'ReservationRelease', 'SeparationOutbound')");
                    table.ForeignKey(
                        name: "FK_estoque_movimentacoes_catalogo_produtos_produto_id",
                        column: x => x.produto_id,
                        principalSchema: "comercial",
                        principalTable: "catalogo_produtos",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_estoque_movimentacoes_estoque_lotes_lote_id",
                        column: x => x.lote_id,
                        principalSchema: "logistica",
                        principalTable: "estoque_lotes",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_estoque_movimentacoes_usuarios_usuario_id",
                        column: x => x.usuario_id,
                        principalSchema: "core",
                        principalTable: "usuarios",
                        principalColumn: "id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "ux_catalogo_produtos_sku",
                schema: "comercial",
                table: "catalogo_produtos",
                column: "sku",
                unique: true,
                filter: "sku IS NOT NULL");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_caixa_alt",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "caixa_altura_cm IS NULL OR caixa_altura_cm > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_caixa_comp",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "caixa_comprimento_cm IS NULL OR caixa_comprimento_cm > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_caixa_larg",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "caixa_largura_cm IS NULL OR caixa_largura_cm > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_caixa_peso",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "caixa_peso_bruto_kg IS NULL OR caixa_peso_bruto_kg > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_peso_liquido",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "peso_liquido_unit_g IS NULL OR peso_liquido_unit_g > 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_catalogo_produtos_unidades_caixa",
                schema: "comercial",
                table: "catalogo_produtos",
                sql: "unidades_por_caixa IS NULL OR unidades_por_caixa > 0");

            migrationBuilder.CreateIndex(
                name: "IX_estoque_lotes_produto_id_data_validade",
                schema: "logistica",
                table: "estoque_lotes",
                columns: new[] { "produto_id", "data_validade" });

            migrationBuilder.CreateIndex(
                name: "ux_estoque_lotes_produto_lote",
                schema: "logistica",
                table: "estoque_lotes",
                columns: new[] { "produto_id", "lote" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_estoque_movimentacoes_lote_id_ocorrido_em",
                schema: "logistica",
                table: "estoque_movimentacoes",
                columns: new[] { "lote_id", "ocorrido_em" });

            migrationBuilder.CreateIndex(
                name: "IX_estoque_movimentacoes_produto_id_ocorrido_em",
                schema: "logistica",
                table: "estoque_movimentacoes",
                columns: new[] { "produto_id", "ocorrido_em" });

            migrationBuilder.CreateIndex(
                name: "IX_estoque_movimentacoes_usuario_id",
                schema: "logistica",
                table: "estoque_movimentacoes",
                column: "usuario_id");

            migrationBuilder.CreateIndex(
                name: "ux_prazos_padronizados_pais_modal",
                schema: "logistica",
                table: "prazos_padronizados",
                columns: new[] { "pais_destino", "modal" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "estoque_movimentacoes",
                schema: "logistica");

            migrationBuilder.DropTable(
                name: "prazos_padronizados",
                schema: "logistica");

            migrationBuilder.DropTable(
                name: "estoque_lotes",
                schema: "logistica");

            migrationBuilder.DropIndex(
                name: "ux_catalogo_produtos_sku",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_caixa_alt",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_caixa_comp",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_caixa_larg",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_caixa_peso",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_peso_liquido",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropCheckConstraint(
                name: "ck_catalogo_produtos_unidades_caixa",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "ativo",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "caixa_altura_cm",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "caixa_comprimento_cm",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "caixa_largura_cm",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "caixa_peso_bruto_kg",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "categoria",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "descricao_internacional",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "ncm",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "peso_liquido_unit_g",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "sku",
                schema: "comercial",
                table: "catalogo_produtos");

            migrationBuilder.DropColumn(
                name: "unidades_por_caixa",
                schema: "comercial",
                table: "catalogo_produtos");
        }
    }
}
