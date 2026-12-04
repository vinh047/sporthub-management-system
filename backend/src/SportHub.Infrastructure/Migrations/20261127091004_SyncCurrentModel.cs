using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class SyncCurrentModel : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StaffPermissionOverrides_Permissions_PermissionId",
                table: "StaffPermissionOverrides");

            migrationBuilder.DropIndex(
                name: "IX_StaffPermissionOverrides_StaffProfileId",
                table: "StaffPermissionOverrides");

            migrationBuilder.CreateIndex(
                name: "IX_StaffPermissionOverrides_AssignedByAdminId",
                table: "StaffPermissionOverrides",
                column: "AssignedByAdminId");

            migrationBuilder.CreateIndex(
                name: "IX_StaffPermissionOverrides_StaffProfileId_PermissionId",
                table: "StaffPermissionOverrides",
                columns: new[] { "StaffProfileId", "PermissionId" },
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_StaffPermissionOverrides_Permissions_PermissionId",
                table: "StaffPermissionOverrides",
                column: "PermissionId",
                principalTable: "Permissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_StaffPermissionOverrides_Users_AssignedByAdminId",
                table: "StaffPermissionOverrides",
                column: "AssignedByAdminId",
                principalTable: "Users",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_StaffPermissionOverrides_Permissions_PermissionId",
                table: "StaffPermissionOverrides");

            migrationBuilder.DropForeignKey(
                name: "FK_StaffPermissionOverrides_Users_AssignedByAdminId",
                table: "StaffPermissionOverrides");

            migrationBuilder.DropIndex(
                name: "IX_StaffPermissionOverrides_AssignedByAdminId",
                table: "StaffPermissionOverrides");

            migrationBuilder.DropIndex(
                name: "IX_StaffPermissionOverrides_StaffProfileId_PermissionId",
                table: "StaffPermissionOverrides");

            migrationBuilder.CreateIndex(
                name: "IX_StaffPermissionOverrides_StaffProfileId",
                table: "StaffPermissionOverrides",
                column: "StaffProfileId");

            migrationBuilder.AddForeignKey(
                name: "FK_StaffPermissionOverrides_Permissions_PermissionId",
                table: "StaffPermissionOverrides",
                column: "PermissionId",
                principalTable: "Permissions",
                principalColumn: "Id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
