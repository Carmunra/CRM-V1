using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddProposalApprovalDecision : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "aprovacao_decidida_em",
                schema: "comercial",
                table: "propostas",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "aprovacao_observacao",
                schema: "comercial",
                table: "propostas",
                type: "character varying(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "status_aprovacao",
                schema: "comercial",
                table: "propostas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "NotRequired");

            migrationBuilder.CreateIndex(
                name: "IX_propostas_aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas",
                column: "aprovacao_decidida_por_id");

            migrationBuilder.AddCheckConstraint(
                name: "ck_propostas_status_aprovacao",
                schema: "comercial",
                table: "propostas",
                sql: "status_aprovacao IN ('NotRequired', 'Pending', 'Approved', 'Rejected')");

            migrationBuilder.AddForeignKey(
                name: "FK_propostas_usuarios_aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas",
                column: "aprovacao_decidida_por_id",
                principalSchema: "core",
                principalTable: "usuarios",
                principalColumn: "id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_propostas_usuarios_aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropIndex(
                name: "IX_propostas_aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_propostas_status_aprovacao",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "aprovacao_decidida_em",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "aprovacao_decidida_por_id",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "aprovacao_observacao",
                schema: "comercial",
                table: "propostas");

            migrationBuilder.DropColumn(
                name: "status_aprovacao",
                schema: "comercial",
                table: "propostas");
        }
    }
}
