using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Renaissance.Api.Migrations
{
    /// <inheritdoc />
    public partial class MakeClientFieldsOptional : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_tipo_fornecedor",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_fornecedor",
                schema: "comercial",
                table: "clientes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30);

            migrationBuilder.AlterColumn<string>(
                name: "site",
                schema: "comercial",
                table: "clientes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000);

            migrationBuilder.AlterColumn<string>(
                name: "instagram",
                schema: "comercial",
                table: "clientes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500);

            migrationBuilder.AlterColumn<string>(
                name: "contato_nome",
                schema: "comercial",
                table: "clientes",
                type: "character varying(160)",
                maxLength: 160,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(160)",
                oldMaxLength: 160);

            migrationBuilder.AlterColumn<string>(
                name: "contato_email",
                schema: "comercial",
                table: "clientes",
                type: "character varying(254)",
                maxLength: 254,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254);

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_tipo_fornecedor",
                schema: "comercial",
                table: "clientes",
                sql: "tipo_fornecedor IS NULL OR tipo_fornecedor IN ('Clinic', 'Pharmacy', 'Wholesaler', 'Distributor', 'Reseller')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_clientes_tipo_fornecedor",
                schema: "comercial",
                table: "clientes");

            migrationBuilder.AlterColumn<string>(
                name: "tipo_fornecedor",
                schema: "comercial",
                table: "clientes",
                type: "character varying(30)",
                maxLength: 30,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(30)",
                oldMaxLength: 30,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "site",
                schema: "comercial",
                table: "clientes",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "instagram",
                schema: "comercial",
                table: "clientes",
                type: "character varying(500)",
                maxLength: 500,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(500)",
                oldMaxLength: 500,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "contato_nome",
                schema: "comercial",
                table: "clientes",
                type: "character varying(160)",
                maxLength: 160,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(160)",
                oldMaxLength: 160,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "contato_email",
                schema: "comercial",
                table: "clientes",
                type: "character varying(254)",
                maxLength: 254,
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "character varying(254)",
                oldMaxLength: 254,
                oldNullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_clientes_tipo_fornecedor",
                schema: "comercial",
                table: "clientes",
                sql: "tipo_fornecedor IN ('Clinic', 'Pharmacy', 'Wholesaler', 'Distributor', 'Reseller')");
        }
    }
}
