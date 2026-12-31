using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Customer.Api.Migrations;

/// <inheritdoc />
public partial class _20261230202216_AddAuditColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_customers_civil_id",
            table: "customers");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "customers",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "customers",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "customers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "customers",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "customers",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_customers_civil_id",
            table: "customers",
            column: "civil_id",
            unique: true,
            filter: "deleted_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_customers_civil_id",
            table: "customers");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "customers");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "customers");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "customers");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "customers");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "customers");

        migrationBuilder.CreateIndex(
            name: "ix_customers_civil_id",
            table: "customers",
            column: "civil_id",
            unique: true);
    }
}
