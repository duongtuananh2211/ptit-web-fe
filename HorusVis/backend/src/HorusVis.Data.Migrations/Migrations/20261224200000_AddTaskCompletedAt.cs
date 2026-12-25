using System;
using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HorusVis.Data.Migrations.Migrations;

[DbContext(typeof(HorusVisDbContext))]
[Migration("20261224200000_AddTaskCompletedAt")]
public sealed class AddTaskCompletedAt : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<DateTimeOffset>(
            name: "CompletedAt",
            schema: "horusvis",
            table: "Tasks",
            type: "timestamp with time zone",
            nullable: true);

        // Best available date for tasks that were already Done.
        migrationBuilder.Sql("""
            UPDATE horusvis."Tasks" SET "CompletedAt" = COALESCE("UpdatedAt", "CreatedAt") WHERE "Status" = 'Done';
            """);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropColumn(name: "CompletedAt", schema: "horusvis", table: "Tasks");
    }
}
