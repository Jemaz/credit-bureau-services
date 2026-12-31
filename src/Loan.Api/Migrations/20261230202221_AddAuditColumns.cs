using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Loan.Api.Migrations;

/// <inheritdoc />
public partial class _20261230202221_AddAuditColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "payments",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "payments",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "payments",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "payments",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "payments",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "loans",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "loans",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "loans",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "loans",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "loans",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "litigations",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "litigations",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "litigations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "litigations",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "litigations",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "created_at",
            table: "payments");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "payments");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "payments");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "payments");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "payments");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "loans");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "loans");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "loans");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "loans");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "loans");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "litigations");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "litigations");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "litigations");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "litigations");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "litigations");
    }
}
