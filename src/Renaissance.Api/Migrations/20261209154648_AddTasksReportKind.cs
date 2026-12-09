using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class AddTasksReportKind : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_relatorios_tipo",
                schema: "comercial",
                table: "relatorios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_relatorios_tipo",
                schema: "comercial",
                table: "relatorios",
                sql: "tipo IN ('Daily', 'Weekly', 'Tasks', 'Executive', 'Salesperson', 'Visit')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_relatorios_tipo",
                schema: "comercial",
                table: "relatorios");

            migrationBuilder.AddCheckConstraint(
                name: "ck_relatorios_tipo",
                schema: "comercial",
                table: "relatorios",
                sql: "tipo IN ('Daily', 'Weekly', 'Executive', 'Salesperson', 'Visit')");
        }
    }
}
