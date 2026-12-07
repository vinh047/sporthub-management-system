using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using SportHub.Infrastructure.Persistence;

#nullable disable

namespace SportHub.Infrastructure.Migrations
{
    /// <summary>
    /// Gắn voucher đã áp dụng vào đơn đặt sân (để nhả voucher khi đơn chưa thanh toán bị hủy/hết hạn)
    /// và chuẩn hóa khung giờ cao điểm 17:00–22:00 theo quy tắc nghiệp vụ 3.2.
    /// </summary>
    [DbContext(typeof(SportHubDbContext))]
    [Migration("20261207100000_AddBookingVoucherAndPeakHours")]
    public partial class AddBookingVoucherAndPeakHours : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "UserVoucherId",
                table: "Bookings",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Bookings_UserVoucherId",
                table: "Bookings",
                column: "UserVoucherId",
                unique: true,
                filter: "[UserVoucherId] IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_Bookings_UserVouchers_UserVoucherId",
                table: "Bookings",
                column: "UserVoucherId",
                principalTable: "UserVouchers",
                principalColumn: "Id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(
                "UPDATE [TimeSlots] SET [IsDefaultPeak] = 1 WHERE [StartTime] >= '17:00' AND [EndTime] <= '22:00';");
            migrationBuilder.Sql(
                "UPDATE [SystemSettings] SET [ParamValue] = N'22:00' WHERE [ParamKey] = N'PEAK_HOURS_END' AND [ParamValue] = N'21:00';");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(
                "UPDATE [SystemSettings] SET [ParamValue] = N'21:00' WHERE [ParamKey] = N'PEAK_HOURS_END' AND [ParamValue] = N'22:00';");
            migrationBuilder.Sql(
                "UPDATE [TimeSlots] SET [IsDefaultPeak] = 0 WHERE [StartTime] = '21:00' AND [EndTime] = '22:00';");

            migrationBuilder.DropForeignKey(
                name: "FK_Bookings_UserVouchers_UserVoucherId",
                table: "Bookings");

            migrationBuilder.DropIndex(
                name: "IX_Bookings_UserVoucherId",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "UserVoucherId",
                table: "Bookings");
        }
    }
}
