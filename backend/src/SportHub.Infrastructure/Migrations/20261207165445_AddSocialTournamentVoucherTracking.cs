using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddSocialTournamentVoucherTracking : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "TournamentTeams",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "UserVoucherId",
                table: "TournamentTeams",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "DiscountAmount",
                table: "SocialParticipants",
                type: "decimal(18,2)",
                precision: 18,
                scale: 2,
                nullable: false,
                defaultValue: 0m);

            migrationBuilder.AddColumn<int>(
                name: "UserVoucherId",
                table: "SocialParticipants",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_TournamentTeams_UserVoucherId",
                table: "TournamentTeams",
                column: "UserVoucherId",
                unique: true,
                filter: "[UserVoucherId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_SocialParticipants_UserVoucherId",
                table: "SocialParticipants",
                column: "UserVoucherId",
                unique: true,
                filter: "[UserVoucherId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_SocialParticipants_UserVouchers_UserVoucherId",
                table: "SocialParticipants",
                column: "UserVoucherId",
                principalTable: "UserVouchers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_TournamentTeams_UserVouchers_UserVoucherId",
                table: "TournamentTeams",
                column: "UserVoucherId",
                principalTable: "UserVouchers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_SocialParticipants_UserVouchers_UserVoucherId",
                table: "SocialParticipants");

            migrationBuilder.DropForeignKey(
                name: "FK_TournamentTeams_UserVouchers_UserVoucherId",
                table: "TournamentTeams");

            migrationBuilder.DropIndex(
                name: "IX_TournamentTeams_UserVoucherId",
                table: "TournamentTeams");

            migrationBuilder.DropIndex(
                name: "IX_SocialParticipants_UserVoucherId",
                table: "SocialParticipants");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "TournamentTeams");

            migrationBuilder.DropColumn(
                name: "UserVoucherId",
                table: "TournamentTeams");

            migrationBuilder.DropColumn(
                name: "DiscountAmount",
                table: "SocialParticipants");

            migrationBuilder.DropColumn(
                name: "UserVoucherId",
                table: "SocialParticipants");
        }
    }
}
