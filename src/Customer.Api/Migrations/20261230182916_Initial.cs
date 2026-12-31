using System;
using Customer.Api;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Customer.Api.Migrations;

/// <inheritdoc />
public partial class _20261230182916_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:loan_eligibility", "Blocked,Eligible");

        migrationBuilder.CreateTable(
            name: "customers",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                civil_id = table.Column<string>(type: "character(12)", fixedLength: true, maxLength: 12, nullable: false),
                name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                date_of_birth = table.Column<DateOnly>(type: "date", nullable: false),
                loan_eligibility = table.Column<LoanEligibility>(type: "loan_eligibility", nullable: false, defaultValue: LoanEligibility.Eligible)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_customers", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_customers_civil_id",
            table: "customers",
            column: "civil_id",
            unique: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "customers");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:loan_eligibility", "Blocked,Eligible");
    }
}
