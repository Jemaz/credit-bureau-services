using System;
using Loan.Api;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loan.Api.Migrations;

/// <inheritdoc />
public partial class _20261230182916_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:litigation_status", "Guilty,Innocent,Pending")
            .Annotation("Npgsql:Enum:loan_status", "Closed,Open");

        migrationBuilder.CreateTable(
            name: "loans",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                start_date = table.Column<DateOnly>(type: "date", nullable: false),
                tenor_months = table.Column<int>(type: "integer", nullable: false),
                amount_in_fils = table.Column<long>(type: "bigint", nullable: false),
                annual_rate_percent = table.Column<decimal>(type: "numeric(6,3)", precision: 6, scale: 3, nullable: false),
                status = table.Column<LoanStatus>(type: "loan_status", nullable: false, defaultValue: LoanStatus.Open)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_loans", x => x.id);
                table.CheckConstraint("ck_loans_values", "amount_in_fils > 0 AND annual_rate_percent >= 0 AND tenor_months > 0");
            });

        migrationBuilder.CreateTable(
            name: "litigations",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                court_id = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                loan_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                status = table.Column<LitigationStatus>(type: "litigation_status", nullable: false, defaultValue: LitigationStatus.Pending),
                verdict_date = table.Column<DateOnly>(type: "date", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_litigations", x => x.id);
                table.CheckConstraint("ck_litigations_verdict", "(status = 'Pending') = (verdict_date IS NULL)");
                table.ForeignKey(
                    name: "fk_litigations_loans_loan_id",
                    column: x => x.loan_id,
                    principalTable: "loans",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "payments",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                loan_id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                institution_id = table.Column<Guid>(type: "uuid", nullable: false),
                payment_date = table.Column<DateOnly>(type: "date", nullable: false),
                amount_paid_in_fils = table.Column<long>(type: "bigint", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_payments", x => x.id);
                table.CheckConstraint("ck_payments_amount_paid", "amount_paid_in_fils > 0");
                table.ForeignKey(
                    name: "fk_payments_loans_loan_id",
                    column: x => x.loan_id,
                    principalTable: "loans",
                    principalColumn: "id",
                    onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex(
            name: "ix_litigations_customer_id",
            table: "litigations",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_litigations_loan_id",
            table: "litigations",
            column: "loan_id");

        migrationBuilder.CreateIndex(
            name: "ix_loans_customer_id",
            table: "loans",
            column: "customer_id");

        migrationBuilder.CreateIndex(
            name: "ix_payments_customer_id_payment_date",
            table: "payments",
            columns: new[] { "customer_id", "payment_date" });

        migrationBuilder.CreateIndex(
            name: "ix_payments_loan_id",
            table: "payments",
            column: "loan_id");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "litigations");

        migrationBuilder.DropTable(
            name: "payments");

        migrationBuilder.DropTable(
            name: "loans");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:litigation_status", "Guilty,Innocent,Pending")
            .OldAnnotation("Npgsql:Enum:loan_status", "Closed,Open");
    }
}
