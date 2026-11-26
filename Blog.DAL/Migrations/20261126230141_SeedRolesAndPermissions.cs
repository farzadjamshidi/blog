using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

#pragma warning disable CA1814 // Prefer jagged arrays over multidimensional

namespace Blog.DAL.Migrations
{
    /// <inheritdoc />
    public partial class SeedRolesAndPermissions : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropPrimaryKey(
                name: "PK_UserRoles",
                table: "UserRoles");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserRoles",
                type: "nvarchar(450)",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "nvarchar(max)",
                oldNullable: true);

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserRoles",
                table: "UserRoles",
                columns: new[] { "UserId", "RoleId" });

            migrationBuilder.InsertData(
                table: "RoleClaims",
                columns: new[] { "Id", "ClaimType", "ClaimValue", "RoleId" },
                values: new object[,]
                {
                    { 1, "permission", "posts.create", "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60" },
                    { 2, "permission", "posts.edit", "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60" },
                    { 3, "permission", "posts.delete", "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60" },
                    { 4, "permission", "posts.moderate", "2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a" },
                    { 5, "permission", "comments.delete", "2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a" }
                });

            migrationBuilder.InsertData(
                table: "Roles",
                columns: new[] { "Id", "ConcurrencyStamp", "Name", "NormalizedName" },
                values: new object[,]
                {
                    { "2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a", "c4f2a1d3-moderator-seed", "Moderator", "MODERATOR" },
                    { "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60", "b3e1f0c2-author-seed", "Author", "AUTHOR" }
                });

            // Backfill (hand-written): every existing user becomes an
            // Author, so nobody loses the ability to post once
            // permissions start being enforced. New users get the role at
            // registration instead. Idempotent via NOT EXISTS.
            migrationBuilder.Sql(@"
                INSERT INTO UserRoles (UserId, RoleId)
                SELECT u.Id, '8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60'
                FROM Users u
                WHERE NOT EXISTS (
                    SELECT 1 FROM UserRoles ur
                    WHERE ur.UserId = u.Id AND ur.RoleId = '8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60');");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            // Hand-written: the old key (RoleId alone) can't hold more than
            // one user per role, so assignments of the seeded roles must
            // go before it's restored.
            migrationBuilder.Sql(@"
                DELETE FROM UserRoles
                WHERE RoleId IN ('8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60', '2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a');");

            migrationBuilder.DropPrimaryKey(
                name: "PK_UserRoles",
                table: "UserRoles");

            migrationBuilder.DeleteData(
                table: "RoleClaims",
                keyColumn: "Id",
                keyValue: 1);

            migrationBuilder.DeleteData(
                table: "RoleClaims",
                keyColumn: "Id",
                keyValue: 2);

            migrationBuilder.DeleteData(
                table: "RoleClaims",
                keyColumn: "Id",
                keyValue: 3);

            migrationBuilder.DeleteData(
                table: "RoleClaims",
                keyColumn: "Id",
                keyValue: 4);

            migrationBuilder.DeleteData(
                table: "RoleClaims",
                keyColumn: "Id",
                keyValue: 5);

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: "2d7e9b1a-6c4f-4a3e-8b2d-0f1e2d3c4b5a");

            migrationBuilder.DeleteData(
                table: "Roles",
                keyColumn: "Id",
                keyValue: "8f1c2a4e-3b6d-4e7f-9a10-1b2c3d4e5f60");

            migrationBuilder.AlterColumn<string>(
                name: "UserId",
                table: "UserRoles",
                type: "nvarchar(max)",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(450)");

            migrationBuilder.AddPrimaryKey(
                name: "PK_UserRoles",
                table: "UserRoles",
                column: "RoleId");
        }
    }
}
