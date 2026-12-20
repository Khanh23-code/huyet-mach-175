using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase2ConcurrencyAndConstraints : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_active_appointment_per_day",
                table: "donation_appointments");

            migrationBuilder.DropIndex(
                name: "IX_blood_bags_session_id",
                table: "blood_bags");

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "donation_sessions",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "blood_handover_sessions",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.AddColumn<uint>(
                name: "xmin",
                table: "blood_bags",
                type: "xid",
                rowVersion: true,
                nullable: false,
                defaultValue: 0u);

            migrationBuilder.CreateIndex(
                name: "uq_active_appointment_per_day",
                table: "donation_appointments",
                columns: new[] { "donor_id", "appointment_date" },
                unique: true,
                filter: "status IN ('BOOKED', 'CHECKED_IN')");

            migrationBuilder.AddCheckConstraint(
                name: "ck_blood_request_items_allocated_lte_requested",
                table: "blood_request_items",
                sql: "allocated_units >= 0 AND allocated_units <= requested_units");

            migrationBuilder.CreateIndex(
                name: "uq_blood_bags_primary_session",
                table: "blood_bags",
                column: "session_id",
                unique: true,
                filter: "session_id IS NOT NULL AND parent_bag_id IS NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "uq_active_appointment_per_day",
                table: "donation_appointments");

            migrationBuilder.DropCheckConstraint(
                name: "ck_blood_request_items_allocated_lte_requested",
                table: "blood_request_items");

            migrationBuilder.DropIndex(
                name: "uq_blood_bags_primary_session",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "blood_handover_sessions");

            migrationBuilder.DropColumn(
                name: "xmin",
                table: "blood_bags");

            migrationBuilder.CreateIndex(
                name: "uq_active_appointment_per_day",
                table: "donation_appointments",
                columns: new[] { "donor_id", "appointment_date" },
                unique: true,
                filter: "status = 'BOOKED'");

            migrationBuilder.CreateIndex(
                name: "IX_blood_bags_session_id",
                table: "blood_bags",
                column: "session_id");
        }
    }
}
