using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Scoring.Api;

#nullable disable

namespace Scoring.Api.Migrations;

/// <inheritdoc />
public partial class _20261231103144_AddGradeHistory : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "credit_score_history",
            columns: table => new
            {
                id = table.Column<Guid>(type: "uuid", nullable: false),
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                grade = table.Column<Grade>(type: "credit_grade", nullable: false),
                calculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false),
                created_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false, defaultValueSql: "now()"),
                edited_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                deleted_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: true),
                created_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false, defaultValue: "system"),
                edited_by = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credit_score_history", x => x.id);
            });

        migrationBuilder.CreateIndex(
            name: "ix_credit_score_history_customer_id_calculated_at",
            table: "credit_score_history",
            columns: new[] { "customer_id", "calculated_at" });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "credit_score_history");
    }
}
