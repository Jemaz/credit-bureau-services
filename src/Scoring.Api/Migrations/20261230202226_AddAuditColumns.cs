using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Scoring.Api.Migrations;

/// <inheritdoc />
public partial class _20261230202226_AddAuditColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "credit_scores",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "credit_scores",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "credit_scores",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "credit_scores",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "credit_scores",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "created_at",
            table: "credit_scores");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "credit_scores");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "credit_scores");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "credit_scores");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "credit_scores");
    }
}
