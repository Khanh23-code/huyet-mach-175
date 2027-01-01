using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase5CClinicalPart1Schema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AlterColumn<string>(
                name: "patient_rh",
                table: "blood_requests",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AlterColumn<string>(
                name: "patient_blood_type",
                table: "blood_requests",
                type: "text",
                nullable: true,
                oldClrType: typeof(string),
                oldType: "text");

            migrationBuilder.AddColumn<bool>(
                name: "has_recent_transfusion_or_pregnancy",
                table: "blood_requests",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "issuance_mode",
                table: "blood_requests",
                type: "text",
                nullable: false,
                defaultValue: "");

            migrationBuilder.AddColumn<DateOnly>(
                name: "patient_date_of_birth",
                table: "blood_requests",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "patient_gender",
                table: "blood_requests",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "patient_id",
                table: "blood_requests",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "physician_emergency_approval",
                table: "blood_requests",
                type: "character varying(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "crossmatch_id",
                table: "blood_allocations",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "expiry_warning_notified_at",
                table: "blood_allocations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "reservation_expires_at",
                table: "blood_allocations",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "patients",
                columns: table => new
                {
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_code = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    full_name = table.Column<string>(type: "character varying(100)", maxLength: 100, nullable: false),
                    date_of_birth = table.Column<DateOnly>(type: "date", nullable: true),
                    gender = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    confirmed_blood_type = table.Column<string>(type: "text", nullable: true),
                    confirmed_rh = table.Column<string>(type: "text", nullable: true),
                    has_irregular_antibody = table.Column<bool>(type: "boolean", nullable: false),
                    history_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_patients", x => x.patient_id);
                });

            migrationBuilder.CreateTable(
                name: "patient_blood_samples",
                columns: table => new
                {
                    sample_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sample_code = table.Column<string>(type: "character varying(40)", maxLength: 40, nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    collected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    received_by = table.Column<Guid>(type: "uuid", nullable: false),
                    has_recent_transfusion_or_pregnancy = table.Column<bool>(type: "boolean", nullable: false),
                    expires_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    retention_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    condition = table.Column<string>(type: "text", nullable: false),
                    is_acceptable = table.Column<bool>(type: "boolean", nullable: false),
                    rejection_notes = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    storage_location_note = table.Column<string>(type: "character varying(150)", maxLength: 150, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_patient_blood_samples", x => x.sample_id);
                    table.ForeignKey(
                        name: "FK_patient_blood_samples_blood_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "blood_requests",
                        principalColumn: "request_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_patient_blood_samples_patients_patient_id",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "patient_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_patient_blood_samples_users_received_by",
                        column: x => x.received_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "crossmatch_tests",
                columns: table => new
                {
                    crossmatch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    allocation_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sample_id = table.Column<Guid>(type: "uuid", nullable: false),
                    saline_22c_result = table.Column<string>(type: "text", nullable: false),
                    incubation_37c_result = table.Column<string>(type: "text", nullable: false),
                    ahg_gelcard_result = table.Column<string>(type: "text", nullable: false),
                    auto_control_result = table.Column<string>(type: "text", nullable: false),
                    overall_result = table.Column<string>(type: "text", nullable: false),
                    is_retrospective = table.Column<bool>(type: "boolean", nullable: false),
                    segment_retention_until = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    performed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    performed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    updated_by = table.Column<Guid>(type: "uuid", nullable: true),
                    updated_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_crossmatch_tests", x => x.crossmatch_id);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_blood_allocations_allocation_id",
                        column: x => x.allocation_id,
                        principalTable: "blood_allocations",
                        principalColumn: "allocation_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_blood_bags_bag_id",
                        column: x => x.bag_id,
                        principalTable: "blood_bags",
                        principalColumn: "bag_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_blood_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "blood_requests",
                        principalColumn: "request_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_patient_blood_samples_sample_id",
                        column: x => x.sample_id,
                        principalTable: "patient_blood_samples",
                        principalColumn: "sample_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_users_performed_by",
                        column: x => x.performed_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_crossmatch_tests_users_updated_by",
                        column: x => x.updated_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "patient_immunohematology_tests",
                columns: table => new
                {
                    test_id = table.Column<Guid>(type: "uuid", nullable: false),
                    sample_id = table.Column<Guid>(type: "uuid", nullable: false),
                    patient_id = table.Column<Guid>(type: "uuid", nullable: false),
                    request_id = table.Column<Guid>(type: "uuid", nullable: true),
                    abo_forward = table.Column<string>(type: "text", nullable: false),
                    abo_reverse = table.Column<string>(type: "text", nullable: false),
                    confirmed_blood_type = table.Column<string>(type: "text", nullable: false),
                    confirmed_rh = table.Column<string>(type: "text", nullable: false),
                    antibody_screen_result = table.Column<string>(type: "text", nullable: false),
                    antibody_details = table.Column<string>(type: "character varying(300)", maxLength: 300, nullable: true),
                    has_historical_discrepancy = table.Column<bool>(type: "boolean", nullable: false),
                    discrepancy_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    is_historical_discrepancy_resolved = table.Column<bool>(type: "boolean", nullable: false),
                    performed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    performed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_patient_immunohematology_tests", x => x.test_id);
                    table.ForeignKey(
                        name: "FK_patient_immunohematology_tests_blood_requests_request_id",
                        column: x => x.request_id,
                        principalTable: "blood_requests",
                        principalColumn: "request_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_patient_immunohematology_tests_patient_blood_samples_sample~",
                        column: x => x.sample_id,
                        principalTable: "patient_blood_samples",
                        principalColumn: "sample_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_patient_immunohematology_tests_patients_patient_id",
                        column: x => x.patient_id,
                        principalTable: "patients",
                        principalColumn: "patient_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_patient_immunohematology_tests_users_performed_by",
                        column: x => x.performed_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_blood_requests_patient_id",
                table: "blood_requests",
                column: "patient_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_allocations_crossmatch_id",
                table: "blood_allocations",
                column: "crossmatch_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_allocations_status_reservation_expires_at",
                table: "blood_allocations",
                columns: new[] { "status", "reservation_expires_at" });

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_allocation_id",
                table: "crossmatch_tests",
                column: "allocation_id");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_bag_id",
                table: "crossmatch_tests",
                column: "bag_id");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_overall_result",
                table: "crossmatch_tests",
                column: "overall_result");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_performed_by",
                table: "crossmatch_tests",
                column: "performed_by");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_request_id",
                table: "crossmatch_tests",
                column: "request_id");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_sample_id",
                table: "crossmatch_tests",
                column: "sample_id");

            migrationBuilder.CreateIndex(
                name: "IX_crossmatch_tests_updated_by",
                table: "crossmatch_tests",
                column: "updated_by");

            migrationBuilder.CreateIndex(
                name: "IX_patient_blood_samples_patient_id_received_at",
                table: "patient_blood_samples",
                columns: new[] { "patient_id", "received_at" });

            migrationBuilder.CreateIndex(
                name: "IX_patient_blood_samples_received_by",
                table: "patient_blood_samples",
                column: "received_by");

            migrationBuilder.CreateIndex(
                name: "IX_patient_blood_samples_request_id",
                table: "patient_blood_samples",
                column: "request_id");

            migrationBuilder.CreateIndex(
                name: "IX_patient_blood_samples_sample_code",
                table: "patient_blood_samples",
                column: "sample_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_patient_immunohematology_tests_patient_id_performed_at",
                table: "patient_immunohematology_tests",
                columns: new[] { "patient_id", "performed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_patient_immunohematology_tests_performed_by",
                table: "patient_immunohematology_tests",
                column: "performed_by");

            migrationBuilder.CreateIndex(
                name: "IX_patient_immunohematology_tests_request_id",
                table: "patient_immunohematology_tests",
                column: "request_id");

            migrationBuilder.CreateIndex(
                name: "IX_patient_immunohematology_tests_sample_id",
                table: "patient_immunohematology_tests",
                column: "sample_id");

            migrationBuilder.CreateIndex(
                name: "IX_patients_full_name",
                table: "patients",
                column: "full_name");

            migrationBuilder.CreateIndex(
                name: "IX_patients_patient_code",
                table: "patients",
                column: "patient_code",
                unique: true);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_allocations_crossmatch_tests_crossmatch_id",
                table: "blood_allocations",
                column: "crossmatch_id",
                principalTable: "crossmatch_tests",
                principalColumn: "crossmatch_id",
                onDelete: ReferentialAction.SetNull);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_requests_patients_patient_id",
                table: "blood_requests",
                column: "patient_id",
                principalTable: "patients",
                principalColumn: "patient_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_blood_allocations_crossmatch_tests_crossmatch_id",
                table: "blood_allocations");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_requests_patients_patient_id",
                table: "blood_requests");

            migrationBuilder.DropTable(
                name: "crossmatch_tests");

            migrationBuilder.DropTable(
                name: "patient_immunohematology_tests");

            migrationBuilder.DropTable(
                name: "patient_blood_samples");

            migrationBuilder.DropTable(
                name: "patients");

            migrationBuilder.DropIndex(
                name: "IX_blood_requests_patient_id",
                table: "blood_requests");

            migrationBuilder.DropIndex(
                name: "IX_blood_allocations_crossmatch_id",
                table: "blood_allocations");

            migrationBuilder.DropIndex(
                name: "IX_blood_allocations_status_reservation_expires_at",
                table: "blood_allocations");

            migrationBuilder.DropColumn(
                name: "has_recent_transfusion_or_pregnancy",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "issuance_mode",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "patient_date_of_birth",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "patient_gender",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "patient_id",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "physician_emergency_approval",
                table: "blood_requests");

            migrationBuilder.DropColumn(
                name: "crossmatch_id",
                table: "blood_allocations");

            migrationBuilder.DropColumn(
                name: "expiry_warning_notified_at",
                table: "blood_allocations");

            migrationBuilder.DropColumn(
                name: "reservation_expires_at",
                table: "blood_allocations");

            migrationBuilder.AlterColumn<string>(
                name: "patient_rh",
                table: "blood_requests",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "patient_blood_type",
                table: "blood_requests",
                type: "text",
                nullable: false,
                defaultValue: "",
                oldClrType: typeof(string),
                oldType: "text",
                oldNullable: true);
        }
    }
}
