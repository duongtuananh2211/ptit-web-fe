using HorusVis.Data.Persistence;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HorusVis.Data.Migrations.Migrations;

[DbContext(typeof(HorusVisDbContext))]
[Migration("20261224000000_SeedTeamMembers")]
public sealed class SeedTeamMembers : Migration
{
    private const string UserIds =
        "'d1000000-0000-0000-0000-000000000001', 'd1000000-0000-0000-0000-000000000002', 'd1000000-0000-0000-0000-000000000003', 'd1000000-0000-0000-0000-000000000004', 'd1000000-0000-0000-0000-000000000005', 'd1000000-0000-0000-0000-000000000006'";

    // Each password is the username followed by "123" (PasswordHasher v3 hashes).
    // Every seeded user joins all existing projects so they can be picked as assignees.
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql("""
            INSERT INTO horusvis."Users" ("Id", "Username", "Email", "PasswordHash", "FullName", "RoleId", "Status", "CreatedAt") VALUES
            ('d1000000-0000-0000-0000-000000000001', 'nguyenducvu', 'nguyenducvu@gmail.com', 'AQAAAAIAAYagAAAAEIlZzz3UTfajbW9TqWgisJypBiBTgQpjFbP1k6Z2Jsip+fqD0TKsNI+mjiW9D77iFA==', 'Nguyễn Đức Vũ', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00'),
            ('d1000000-0000-0000-0000-000000000002', 'duongtuananh', 'duongtuananh@gmail.com', 'AQAAAAIAAYagAAAAEL9Gij6Jo/eJeTFzBsXKThsqA7TaKO3RmAFYP/xcPdLQgvGgAn0IfVKDcCUvbsA3FQ==', 'Dương Tuấn Anh', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00'),
            ('d1000000-0000-0000-0000-000000000003', 'buinhuquynh', 'buinhuquynh@gmail.com', 'AQAAAAIAAYagAAAAEEpTtt40/i3UD96RKwm8WG36iswJ/VlkD+opdtyClmz4LwfGa4CLtc1othOE+wfGQg==', 'Bùi Như Quỳnh', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00'),
            ('d1000000-0000-0000-0000-000000000004', 'nguyenvanthong', 'nguyenvanthong@gmail.com', 'AQAAAAIAAYagAAAAED1BQTVIuO0VhXVNowZalbU4kkSrx4Fg7KoGHDlr7Ph7tjk1vhXCj+R4tDBI1b4r2A==', 'Nguyễn Văn Thông', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00'),
            ('d1000000-0000-0000-0000-000000000005', 'vuongthithuy', 'vuongthithuy@gmail.com', 'AQAAAAIAAYagAAAAENYCprEu03h8IzooYTlU6eoYPuD4yWJ3Qf8oCd0rLhiSSS4mpnco0CYvzlK6eQ6jbQ==', 'Vương Thị Thúy', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00'),
            ('d1000000-0000-0000-0000-000000000006', 'tranlamphong', 'tranlamphong@gmail.com', 'AQAAAAIAAYagAAAAEA2O5Sko/1GhQJ3i9EksO9gj2V4wUZKWukEby7dCLgBSULyzgN/5JZjPI/ECCfamsA==', 'Trần Lâm Phong', 'b2b2b2b2-b2b2-b2b2-b2b2-b2b2b2b2b2b2', 'Active', '2026-12-24T00:00:00+00:00')
            ON CONFLICT DO NOTHING;
            """);

        migrationBuilder.Sql($"""
            INSERT INTO horusvis."ProjectMembers" ("Id", "ProjectId", "UserId", "ProjectRole", "MemberStatus", "JoinedAt")
            SELECT gen_random_uuid(), p."Id", u."Id", 'Member', 'Active', now()
            FROM horusvis."Projects" p
            CROSS JOIN horusvis."Users" u
            WHERE u."Id" IN ({UserIds})
              AND NOT EXISTS (
                  SELECT 1 FROM horusvis."ProjectMembers" m
                  WHERE m."ProjectId" = p."Id" AND m."UserId" = u."Id");
            """);
    }

    // Deleting the users also removes their project memberships and task assignments (cascade).
    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.Sql($"""
            DELETE FROM horusvis."Users" WHERE "Id" IN ({UserIds});
            """);
    }
}
