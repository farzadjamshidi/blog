using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Blog.DAL.Migrations
{
    /// <inheritdoc />
    public partial class AddPostInteractionOwner : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            // Hand-written: reactions made before this migration have no owner
            // and can't get one, so they are all deleted.
            migrationBuilder.Sql("DELETE FROM PostInteraction;");

            migrationBuilder.DropIndex(
                name: "IX_PostInteraction_PostId",
                table: "PostInteraction");

            // No default: an insert without an owner must fail.
            migrationBuilder.AddColumn<Guid>(
                name: "UserProfileId",
                table: "PostInteraction",
                type: "uniqueidentifier",
                nullable: false);

            migrationBuilder.CreateIndex(
                name: "IX_PostInteraction_PostId_UserProfileId_Type",
                table: "PostInteraction",
                columns: new[] { "PostId", "UserProfileId", "Type" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_PostInteraction_UserProfileId",
                table: "PostInteraction",
                column: "UserProfileId");

            migrationBuilder.AddForeignKey(
                name: "FK_PostInteraction_UserProfiles_UserProfileId",
                table: "PostInteraction",
                column: "UserProfileId",
                principalTable: "UserProfiles",
                principalColumn: "Id");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_PostInteraction_UserProfiles_UserProfileId",
                table: "PostInteraction");

            migrationBuilder.DropIndex(
                name: "IX_PostInteraction_PostId_UserProfileId_Type",
                table: "PostInteraction");

            migrationBuilder.DropIndex(
                name: "IX_PostInteraction_UserProfileId",
                table: "PostInteraction");

            migrationBuilder.DropColumn(
                name: "UserProfileId",
                table: "PostInteraction");

            migrationBuilder.CreateIndex(
                name: "IX_PostInteraction_PostId",
                table: "PostInteraction",
                column: "PostId");
        }
    }
}
