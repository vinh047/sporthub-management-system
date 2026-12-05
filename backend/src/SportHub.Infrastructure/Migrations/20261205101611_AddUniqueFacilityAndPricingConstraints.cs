using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace SportHub.Infrastructure.Migrations
{
    /// <inheritdoc />
    public partial class AddUniqueFacilityAndPricingConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PriceRuleDetails_PolicyId",
                table: "PriceRuleDetails");

            migrationBuilder.DropIndex(
                name: "IX_PricePolicies_FacilityId",
                table: "PricePolicies");

            migrationBuilder.CreateIndex(
                name: "IX_PriceRuleDetails_PolicyId_TimeSlotId",
                table: "PriceRuleDetails",
                columns: new[] { "PolicyId", "TimeSlotId" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PriceRuleDetails_HourlyRate_Positive",
                table: "PriceRuleDetails",
                sql: "[HourlyRate] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_PricePolicies_FacilityId_SportId_EffectiveFrom",
                table: "PricePolicies",
                columns: new[] { "FacilityId", "SportId", "EffectiveFrom" },
                unique: true);

            migrationBuilder.AddCheckConstraint(
                name: "CK_PricePolicies_BasePrice_Positive",
                table: "PricePolicies",
                sql: "[BasePrice] > 0");

            migrationBuilder.CreateIndex(
                name: "IX_Facilities_Name",
                table: "Facilities",
                column: "Name",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_PriceRuleDetails_PolicyId_TimeSlotId",
                table: "PriceRuleDetails");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PriceRuleDetails_HourlyRate_Positive",
                table: "PriceRuleDetails");

            migrationBuilder.DropIndex(
                name: "IX_PricePolicies_FacilityId_SportId_EffectiveFrom",
                table: "PricePolicies");

            migrationBuilder.DropCheckConstraint(
                name: "CK_PricePolicies_BasePrice_Positive",
                table: "PricePolicies");

            migrationBuilder.DropIndex(
                name: "IX_Facilities_Name",
                table: "Facilities");

            migrationBuilder.CreateIndex(
                name: "IX_PriceRuleDetails_PolicyId",
                table: "PriceRuleDetails",
                column: "PolicyId");

            migrationBuilder.CreateIndex(
                name: "IX_PricePolicies_FacilityId",
                table: "PricePolicies",
                column: "FacilityId");
        }
    }
}
