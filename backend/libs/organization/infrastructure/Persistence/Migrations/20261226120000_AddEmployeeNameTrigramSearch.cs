using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SmartSolutionsLab.Roomy.Organization.Infrastructure.Persistence.Migrations;

/// <inheritdoc />
public partial class AddEmployeeNameTrigramSearch : Migration
{
    /// <inheritdoc />
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS pg_trgm;");
        migrationBuilder.Sql("CREATE EXTENSION IF NOT EXISTS unaccent;");

        // Stock unaccent is only STABLE and cannot back an index; pinning the dictionary makes it immutable.
        migrationBuilder.Sql(
            """
            CREATE OR REPLACE FUNCTION immutable_unaccent(text)
                RETURNS text
                LANGUAGE sql IMMUTABLE PARALLEL SAFE STRICT
                AS $$ SELECT public.unaccent('public.unaccent', $1) $$;
            """);

        migrationBuilder.Sql(
            """
            CREATE INDEX ix_employees_name_trgm
                ON employees USING gin (immutable_unaccent(name) gin_trgm_ops);
            """);
    }

    /// <inheritdoc />
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("DROP INDEX IF EXISTS ix_employees_name_trgm;");
        migrationBuilder.Sql("DROP FUNCTION IF EXISTS immutable_unaccent(text);");
    }
}
