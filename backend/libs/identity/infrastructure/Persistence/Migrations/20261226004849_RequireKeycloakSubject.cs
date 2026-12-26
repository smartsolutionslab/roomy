using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSolutionsLab.Roomy.Identity.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class _20261226004849_RequireKeycloakSubject : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // No default value, unlike the scaffolded code: an account without a subject must stop the migration, not get an
        // empty identifier. No release has ever stored one.
        migrationBuilder.AlterColumn<Guid>(
            name: "keycloak_subject_identifier",
            table: "users",
            type: "uuid",
            nullable: false,
            oldClrType: typeof(Guid),
            oldType: "uuid",
            oldNullable: true);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AlterColumn<Guid>(
            name: "keycloak_subject_identifier",
            table: "users",
            type: "uuid",
            nullable: true,
            oldClrType: typeof(Guid),
            oldType: "uuid");
    }
}
