using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddOpportunityPauseAndClosure : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "follow_up_date",
                schema: "comercial",
                table: "oportunidades",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_encerramento",
                schema: "comercial",
                table: "oportunidades",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "acao",
                schema: "comercial",
                table: "oportunidade_etapas",
                type: "character varying(20)",
                maxLength: 20,
                nullable: false,
                defaultValue: "StageChanged");

            migrationBuilder.AddColumn<string>(
                name: "feedback",
                schema: "comercial",
                table: "oportunidade_etapas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "follow_up_date",
                schema: "comercial",
                table: "oportunidade_etapas",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "motivo_encerramento",
                schema: "comercial",
                table: "oportunidade_etapas",
                type: "character varying(4000)",
                maxLength: 4000,
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_oportunidades_encerrada_motivo",
                schema: "comercial",
                table: "oportunidades",
                sql: "etapa <> 'Closed' OR (motivo_encerramento IS NOT NULL AND length(trim(motivo_encerramento)) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_oportunidade_etapas_action",
                schema: "comercial",
                table: "oportunidade_etapas",
                sql: "acao IN ('StageChanged', 'Paused', 'Resumed', 'Closed')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_oportunidade_etapas_closed_data",
                schema: "comercial",
                table: "oportunidade_etapas",
                sql: "acao <> 'Closed' OR (motivo_encerramento IS NOT NULL AND length(trim(motivo_encerramento)) > 0 AND feedback IS NOT NULL AND length(trim(feedback)) > 0)");

            migrationBuilder.AddCheckConstraint(
                name: "ck_oportunidade_etapas_paused_data",
                schema: "comercial",
                table: "oportunidade_etapas",
                sql: "acao <> 'Paused' OR (follow_up_date IS NOT NULL AND feedback IS NOT NULL AND length(trim(feedback)) > 0)");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_oportunidades_encerrada_motivo",
                schema: "comercial",
                table: "oportunidades");

            migrationBuilder.DropCheckConstraint(
                name: "ck_oportunidade_etapas_action",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_oportunidade_etapas_closed_data",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropCheckConstraint(
                name: "ck_oportunidade_etapas_paused_data",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropColumn(
                name: "follow_up_date",
                schema: "comercial",
                table: "oportunidades");

            migrationBuilder.DropColumn(
                name: "motivo_encerramento",
                schema: "comercial",
                table: "oportunidades");

            migrationBuilder.DropColumn(
                name: "acao",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropColumn(
                name: "feedback",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropColumn(
                name: "follow_up_date",
                schema: "comercial",
                table: "oportunidade_etapas");

            migrationBuilder.DropColumn(
                name: "motivo_encerramento",
                schema: "comercial",
                table: "oportunidade_etapas");
        }
    }
}
