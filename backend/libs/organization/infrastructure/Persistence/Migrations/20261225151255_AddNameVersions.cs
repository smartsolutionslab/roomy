using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261225151255_AddNameVersions : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(
            name: "name_version",
            table: "rooms",
            type: "integer",
            nullable: false,
            defaultValue: 0);

        migrationBuilder.AddColumn<int>(
            name: "name_version",
            table: "offices",
            type: "integer",
            nullable: false,
            defaultValue: 0);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(
            name: "name_version",
            table: "rooms");

        migrationBuilder.DropColumn(
            name: "name_version",
            table: "offices");
    }
}
