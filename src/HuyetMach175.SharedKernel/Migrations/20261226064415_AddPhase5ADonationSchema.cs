using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase5ADonationSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateOnly>(
                name: "deferral_until",
                table: "pre_screening_surveys",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "preliminary_blood_type",
                table: "pre_screening_surveys",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "rapid_test_technician_id",
                table: "pre_screening_surveys",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "rapid_tested_at",
                table: "pre_screening_surveys",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "deferral_reason_code",
                table: "donors",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "deferred_until",
                table: "donors",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_permanently_deferred",
                table: "donors",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "permanent_deferral_reason",
                table: "donors",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "certificate_issued_at",
                table: "donation_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "collection_duration_seconds",
                table: "donation_sessions",
                type: "integer",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_slow_collection_warning",
                table: "donation_sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "needle_in_at",
                table: "donation_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "needle_out_at",
                table: "donation_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "post_donation_reaction",
                table: "donation_sessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "post_donation_reaction_severity",
                table: "donation_sessions",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "rest_confirmed_at",
                table: "donation_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "rest_confirmed_by",
                table: "donation_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "sample_tube_verified",
                table: "donation_sessions",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "sample_tube_verified_at",
                table: "donation_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "transport_handover_id",
                table: "donation_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "require_rapid_hbsag",
                table: "donation_campaigns",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<Guid>(
                name: "bag_lot_id",
                table: "blood_bags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "bag_lot_number",
                table: "blood_bags",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.CreateTable(
                name: "bag_lots",
                columns: table => new
                {
                    bag_lot_id = table.Column<Guid>(type: "uuid", nullable: false),
                    lot_number = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    bag_type = table.Column<string>(type: "text", nullable: false),
                    anticoagulant_type = table.Column<string>(type: "text", nullable: false),
                    expiry_date = table.Column<DateOnly>(type: "date", nullable: false),
                    manufacturer = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_active = table.Column<bool>(type: "boolean", nullable: false, defaultValue: true),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_bag_lots", x => x.bag_lot_id);
                    table.ForeignKey(
                        name: "FK_bag_lots_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "transport_handover_records",
                columns: table => new
                {
                    transport_handover_id = table.Column<Guid>(type: "uuid", nullable: false),
                    handover_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    campaign_id = table.Column<Guid>(type: "uuid", nullable: true),
                    box_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    temperature_mode = table.Column<string>(type: "text", nullable: false),
                    dispatched_temperature_celsius = table.Column<decimal>(type: "numeric(4,1)", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    dispatched_by = table.Column<Guid>(type: "uuid", nullable: false),
                    dispatched_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    received_by = table.Column<Guid>(type: "uuid", nullable: true),
                    received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    received_temperature_celsius = table.Column<decimal>(type: "numeric(4,1)", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_transport_handover_records", x => x.transport_handover_id);
                    table.ForeignKey(
                        name: "FK_transport_handover_records_donation_campaigns_campaign_id",
                        column: x => x.campaign_id,
                        principalTable: "donation_campaigns",
                        principalColumn: "campaign_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_transport_handover_records_users_dispatched_by",
                        column: x => x.dispatched_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_transport_handover_records_users_received_by",
                        column: x => x.received_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_pre_screening_surveys_rapid_test_technician_id",
                table: "pre_screening_surveys",
                column: "rapid_test_technician_id");

            migrationBuilder.CreateIndex(
                name: "IX_donation_sessions_rest_confirmed_by",
                table: "donation_sessions",
                column: "rest_confirmed_by");

            migrationBuilder.CreateIndex(
                name: "IX_donation_sessions_transport_handover_id",
                table: "donation_sessions",
                column: "transport_handover_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_bags_bag_lot_id",
                table: "blood_bags",
                column: "bag_lot_id");

            migrationBuilder.CreateIndex(
                name: "idx_bag_lots_active_expiry",
                table: "bag_lots",
                columns: new[] { "is_active", "expiry_date" });

            migrationBuilder.CreateIndex(
                name: "IX_bag_lots_created_by",
                table: "bag_lots",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "ux_bag_lots_lot_number",
                table: "bag_lots",
                column: "lot_number",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_transport_handover_status_dispatched",
                table: "transport_handover_records",
                columns: new[] { "status", "dispatched_at" });

            migrationBuilder.CreateIndex(
                name: "IX_transport_handover_records_campaign_id",
                table: "transport_handover_records",
                column: "campaign_id");

            migrationBuilder.CreateIndex(
                name: "IX_transport_handover_records_dispatched_by",
                table: "transport_handover_records",
                column: "dispatched_by");

            migrationBuilder.CreateIndex(
                name: "IX_transport_handover_records_received_by",
                table: "transport_handover_records",
                column: "received_by");

            migrationBuilder.CreateIndex(
                name: "ux_transport_handover_records_code",
                table: "transport_handover_records",
                column: "handover_code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bags_bag_lots_bag_lot_id",
                table: "blood_bags",
                column: "bag_lot_id",
                principalTable: "bag_lots",
                principalColumn: "bag_lot_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_donation_sessions_transport_handover_records_transport_hand~",
                table: "donation_sessions",
                column: "transport_handover_id",
                principalTable: "transport_handover_records",
                principalColumn: "transport_handover_id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_donation_sessions_users_rest_confirmed_by",
                table: "donation_sessions",
                column: "rest_confirmed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_pre_screening_surveys_users_rapid_test_technician_id",
                table: "pre_screening_surveys",
                column: "rapid_test_technician_id",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_blood_bags_bag_lots_bag_lot_id",
                table: "blood_bags");

            migrationBuilder.DropForeignKey(
                name: "FK_donation_sessions_transport_handover_records_transport_hand~",
                table: "donation_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_donation_sessions_users_rest_confirmed_by",
                table: "donation_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_pre_screening_surveys_users_rapid_test_technician_id",
                table: "pre_screening_surveys");

            migrationBuilder.DropTable(
                name: "bag_lots");

            migrationBuilder.DropTable(
                name: "transport_handover_records");

            migrationBuilder.DropIndex(
                name: "IX_pre_screening_surveys_rapid_test_technician_id",
                table: "pre_screening_surveys");

            migrationBuilder.DropIndex(
                name: "IX_donation_sessions_rest_confirmed_by",
                table: "donation_sessions");

            migrationBuilder.DropIndex(
                name: "IX_donation_sessions_transport_handover_id",
                table: "donation_sessions");

            migrationBuilder.DropIndex(
                name: "IX_blood_bags_bag_lot_id",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "deferral_until",
                table: "pre_screening_surveys");

            migrationBuilder.DropColumn(
                name: "preliminary_blood_type",
                table: "pre_screening_surveys");

            migrationBuilder.DropColumn(
                name: "rapid_test_technician_id",
                table: "pre_screening_surveys");

            migrationBuilder.DropColumn(
                name: "rapid_tested_at",
                table: "pre_screening_surveys");

            migrationBuilder.DropColumn(
                name: "deferral_reason_code",
                table: "donors");

            migrationBuilder.DropColumn(
                name: "deferred_until",
                table: "donors");

            migrationBuilder.DropColumn(
                name: "is_permanently_deferred",
                table: "donors");

            migrationBuilder.DropColumn(
                name: "permanent_deferral_reason",
                table: "donors");

            migrationBuilder.DropColumn(
                name: "certificate_issued_at",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "collection_duration_seconds",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "is_slow_collection_warning",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "needle_in_at",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "needle_out_at",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "post_donation_reaction",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "post_donation_reaction_severity",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "rest_confirmed_at",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "rest_confirmed_by",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "sample_tube_verified",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "sample_tube_verified_at",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "transport_handover_id",
                table: "donation_sessions");

            migrationBuilder.DropColumn(
                name: "require_rapid_hbsag",
                table: "donation_campaigns");

            migrationBuilder.DropColumn(
                name: "bag_lot_id",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "bag_lot_number",
                table: "blood_bags");
        }
    }
}
