using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Identity.Api.Migrations;

/// <inheritdoc />
public partial class _20261230202211_AddAuditColumns : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_users_username",
            table: "users");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "users",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "users",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "users",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "created_at",
            table: "institutions",
            type: "timestamp with time zone",
            nullable: false,
            defaultValueSql: "now()");

        migrationBuilder.AddColumn<string>(
            name: "created_by",
            table: "institutions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: false,
            defaultValue: "system");

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "deleted_at",
            table: "institutions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "edited_at",
            table: "institutions",
            type: "timestamp with time zone",
            nullable: true);

        migrationBuilder.AddColumn<string>(
            name: "edited_by",
            table: "institutions",
            type: "character varying(100)",
            maxLength: 100,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "ix_users_username",
            table: "users",
            column: "username",
            unique: true,
            filter: "deleted_at IS NULL");
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(
            name: "ix_users_username",
            table: "users");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "users");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "users");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "users");

        migrationBuilder.DropColumn(
            name: "created_at",
            table: "institutions");

        migrationBuilder.DropColumn(
            name: "created_by",
            table: "institutions");

        migrationBuilder.DropColumn(
            name: "deleted_at",
            table: "institutions");

        migrationBuilder.DropColumn(
            name: "edited_at",
            table: "institutions");

        migrationBuilder.DropColumn(
            name: "edited_by",
            table: "institutions");

        migrationBuilder.CreateIndex(
            name: "ix_users_username",
            table: "users",
            column: "username",
            unique: true);
    }
}
