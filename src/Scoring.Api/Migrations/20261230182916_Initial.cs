using System;
using Microsoft.EntityFrameworkCore.Migrations;
using Scoring.Api;

#nullable disable

namespace Scoring.Api.Migrations;

/// <inheritdoc />
public partial class _20261230182916_Initial : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterDatabase()
            .Annotation("Npgsql:Enum:credit_grade", "A,B,C,F");

        migrationBuilder.CreateTable(
            name: "credit_scores",
            columns: table => new
            {
                customer_id = table.Column<Guid>(type: "uuid", nullable: false),
                grade = table.Column<Grade>(type: "credit_grade", nullable: false),
                calculated_at = table.Column<DateTimeOffset>(type: "timestamp with time zone", nullable: false)
            },
            constraints: table =>
            {
                table.PrimaryKey("pk_credit_scores", x => x.customer_id);
            });
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropTable(
            name: "credit_scores");

        migrationBuilder.AlterDatabase()
            .OldAnnotation("Npgsql:Enum:credit_grade", "A,B,C,F");
    }
}
