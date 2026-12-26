using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddBloodRequestVolumeColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_blood_request_items_allocated_lte_requested",
                table: "blood_request_items");

            migrationBuilder.AddColumn<int>(
                name: "allocated_volume_ml",
                table: "blood_request_items",
                type: "integer",
                nullable: false,
                defaultValue: 0);

            migrationBuilder.AddColumn<bool>(
                name: "is_fulfilled_within_tolerance",
                table: "blood_request_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<int>(
                name: "requested_volume_ml",
                table: "blood_request_items",
                type: "integer",
                nullable: false,
                defaultValue: 250);

            migrationBuilder.AddCheckConstraint(
                name: "ck_blood_request_items_units_non_negative",
                table: "blood_request_items",
                sql: "requested_units >= 0 AND allocated_units >= 0");

            migrationBuilder.AddCheckConstraint(
                name: "ck_blood_request_items_volume_valid",
                table: "blood_request_items",
                sql: "requested_volume_ml > 0 AND allocated_volume_ml >= 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_blood_request_items_units_non_negative",
                table: "blood_request_items");

            migrationBuilder.DropCheckConstraint(
                name: "ck_blood_request_items_volume_valid",
                table: "blood_request_items");

            migrationBuilder.DropColumn(
                name: "allocated_volume_ml",
                table: "blood_request_items");

            migrationBuilder.DropColumn(
                name: "is_fulfilled_within_tolerance",
                table: "blood_request_items");

            migrationBuilder.DropColumn(
                name: "requested_volume_ml",
                table: "blood_request_items");

            migrationBuilder.AddCheckConstraint(
                name: "ck_blood_request_items_allocated_lte_requested",
                table: "blood_request_items",
                sql: "allocated_units >= 0 AND allocated_units <= requested_units");
        }
    }
}
