using System;
using Common;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Api.Migrations;

/// <inheritdoc />
public partial class _20261230182917_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:customer_access", "Read,ReadWrite")
            .Annotation("Npgsql:Enum:user_role", "BankUser,CreditBureauUser");

        migrationBuilder.CreateTable(
            name: "institutions",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_institutions", x => x.id);
            });

        migrationBuilder.CreateTable(
            name: "users",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                username = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                password_hash = table.Column<string>(type: "text", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                role = table.Column<Role>(type: "user_role", nullable: false),
                customer_access = table.Column<CustomerAccess>(type: "customer_access", nullable: false, defaultValue: CustomerAccess.Read)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_users", x => x.id);
                table.ForeignKey(
                    name: "fk_users_institutions_institution_id",
                    column: x => x.institution_id,
                    principalTable: "institutions",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Cascade);
            });

        migrationBuilder.CreateIndex(
            name: "ix_users_institution_id",
            table: "users",
            column: "institution_id");

        migrationBuilder.CreateIndex(
            name: "ix_users_username",
            table: "users",
            column: "username",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "users");

        migrationBuilder.DropTable(
            name: "institutions");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:customer_access", "Read,ReadWrite")
            .OldAnnotation("Npgsql:Enum:user_role", "BankUser,CreditBureauUser");
    }
}
