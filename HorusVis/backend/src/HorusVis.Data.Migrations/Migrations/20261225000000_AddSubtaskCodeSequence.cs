using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HorusVis.Data.Migrations.Migrations;

[DbContext(typeof(HorusVisDbContext))]
[Migration("20261225000000_AddSubtaskCodeSequence")]
public sealed class AddSubtaskCodeSequence : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        // Starts after the highest existing ST-NNN code.
        migrationBuilder.Sql("""
            CREATE SEQUENCE horusvis."SubtaskCodeSeq";
            SELECT setval(
                'horusvis."SubtaskCodeSeq"',
                COALESCE(MAX(CAST(SUBSTRING("SubtaskCode" FROM 4) AS bigint)), 0) + 1,
                false)
            FROM horusvis."Subtasks"
            WHERE "SubtaskCode" ~ '^ST-[0-9]+$';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""DROP SEQUENCE horusvis."SubtaskCodeSeq";""");
    }
}
