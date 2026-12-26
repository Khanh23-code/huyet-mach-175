using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddPhase5BInventorySchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "is_lab_confirmed_blood_group",
                table: "donors",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "abo_forward",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "abo_reverse",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "approved_at",
                table: "blood_test_results",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "approved_by",
                table: "blood_test_results",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "din",
                table: "blood_test_results",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "double_checked_by",
                table: "blood_test_results",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "has_blood_group_discrepancy",
                table: "blood_test_results",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "iqc_passed",
                table: "blood_test_results",
                type: "boolean",
                nullable: false,
                defaultValue: true);

            migrationBuilder.AddColumn<string>(
                name: "malaria_result",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nat_hbv",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nat_hcv",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "nat_hiv",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "blood_test_results",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateOnly>(
                name: "sample_retention_until",
                table: "blood_test_results",
                type: "date",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "sco_value",
                table: "blood_test_results",
                type: "numeric(8,3)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "serum_sample_location",
                table: "blood_test_results",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "weak_d_result",
                table: "blood_test_results",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "disposal_method",
                table: "blood_disposal_records",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "disposed_at",
                table: "blood_disposal_records",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "disposed_by",
                table: "blood_disposal_records",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "execution_notes",
                table: "blood_disposal_records",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "waste_handover_doc_no",
                table: "blood_disposal_records",
                type: "character varying(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "witness_name",
                table: "blood_disposal_records",
                type: "character varying(150)",
                maxLength: 150,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "anticoagulant_type",
                table: "blood_bags",
                type: "text",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "block_reason_code",
                table: "blood_bags",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "confirmatory_typed_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "confirmatory_typed_by",
                table: "blood_bags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "din",
                table: "blood_bags",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "division_code",
                table: "blood_bags",
                type: "character varying(4)",
                maxLength: 4,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "empty_bag_disposed_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "external_din",
                table: "blood_bags",
                type: "character varying(30)",
                maxLength: 30,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "external_product_code",
                table: "blood_bags",
                type: "character varying(20)",
                maxLength: 20,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "final_label_printed_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "final_label_printed_by",
                table: "blood_bags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "intake_inspection_note",
                table: "blood_bags",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "irradiated_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_confirmatory_typed",
                table: "blood_bags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_external",
                table: "blood_bags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_lab_confirmed_blood_group",
                table: "blood_bags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_thawed",
                table: "blood_bags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<bool>(
                name: "is_tti_blocked",
                table: "blood_bags",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "isbt_product_code",
                table: "blood_bags",
                type: "character varying(10)",
                maxLength: 10,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "label_stage",
                table: "blood_bags",
                type: "text",
                nullable: false,
                defaultValue: "QUARANTINE");

            migrationBuilder.AddColumn<DateTime>(
                name: "original_expired_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "received_temperature",
                table: "blood_bags",
                type: "numeric(5,2)",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "release_approved_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "release_approved_by",
                table: "blood_bags",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "thawed_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "washed_at",
                table: "blood_bags",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "cold_chain_excursion_incidents",
                columns: table => new
                {
                    incident_id = table.Column<Guid>(type: "uuid", nullable: false),
                    incident_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    observed_temperature = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    detected_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    affected_bags_count = table.Column<int>(type: "integer", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: false),
                    resolution_notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    reported_by = table.Column<Guid>(type: "uuid", nullable: false),
                    resolved_by = table.Column<Guid>(type: "uuid", nullable: true),
                    resolved_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_cold_chain_excursion_incidents", x => x.incident_id);
                    table.ForeignKey(
                        name: "FK_cold_chain_excursion_incidents_storage_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "storage_locations",
                        principalColumn: "location_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cold_chain_excursion_incidents_users_reported_by",
                        column: x => x.reported_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_cold_chain_excursion_incidents_users_resolved_by",
                        column: x => x.resolved_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "component_pool_mappings",
                columns: table => new
                {
                    mapping_id = table.Column<Guid>(type: "uuid", nullable: false),
                    pooled_bag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    source_bag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    contributed_volume_ml = table.Column<int>(type: "integer", nullable: false),
                    created_by = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_component_pool_mappings", x => x.mapping_id);
                    table.ForeignKey(
                        name: "FK_component_pool_mappings_blood_bags_pooled_bag_id",
                        column: x => x.pooled_bag_id,
                        principalTable: "blood_bags",
                        principalColumn: "bag_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_component_pool_mappings_blood_bags_source_bag_id",
                        column: x => x.source_bag_id,
                        principalTable: "blood_bags",
                        principalColumn: "bag_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_component_pool_mappings_users_created_by",
                        column: x => x.created_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "label_print_logs",
                columns: table => new
                {
                    print_log_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bag_id = table.Column<Guid>(type: "uuid", nullable: false),
                    label_stage = table.Column<string>(type: "text", nullable: false),
                    din = table.Column<string>(type: "character varying(20)", maxLength: 20, nullable: true),
                    isbt_product_code = table.Column<string>(type: "character varying(10)", maxLength: 10, nullable: true),
                    is_reprint = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    reprint_reason = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    printed_by = table.Column<Guid>(type: "uuid", nullable: false),
                    printed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_label_print_logs", x => x.print_log_id);
                    table.ForeignKey(
                        name: "FK_label_print_logs_blood_bags_bag_id",
                        column: x => x.bag_id,
                        principalTable: "blood_bags",
                        principalColumn: "bag_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_label_print_logs_users_printed_by",
                        column: x => x.printed_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_sessions",
                columns: table => new
                {
                    stock_count_id = table.Column<Guid>(type: "uuid", nullable: false),
                    session_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    status = table.Column<string>(type: "text", nullable: false),
                    expected_bags_count = table.Column<int>(type: "integer", nullable: false),
                    scanned_bags_count = table.Column<int>(type: "integer", nullable: false),
                    matched_bags_count = table.Column<int>(type: "integer", nullable: false),
                    missing_bags_count = table.Column<int>(type: "integer", nullable: false),
                    unexpected_bags_count = table.Column<int>(type: "integer", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true),
                    started_by = table.Column<Guid>(type: "uuid", nullable: false),
                    started_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    completed_by = table.Column<Guid>(type: "uuid", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_sessions", x => x.stock_count_id);
                    table.ForeignKey(
                        name: "FK_stock_count_sessions_storage_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "storage_locations",
                        principalColumn: "location_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_stock_count_sessions_users_completed_by",
                        column: x => x.completed_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_stock_count_sessions_users_started_by",
                        column: x => x.started_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "storage_temperature_logs",
                columns: table => new
                {
                    log_id = table.Column<Guid>(type: "uuid", nullable: false),
                    location_id = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_temperature = table.Column<decimal>(type: "numeric(5,2)", nullable: false),
                    is_out_of_range = table.Column<bool>(type: "boolean", nullable: false, defaultValue: false),
                    recorded_by = table.Column<Guid>(type: "uuid", nullable: false),
                    recorded_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_storage_temperature_logs", x => x.log_id);
                    table.ForeignKey(
                        name: "FK_storage_temperature_logs_storage_locations_location_id",
                        column: x => x.location_id,
                        principalTable: "storage_locations",
                        principalColumn: "location_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_storage_temperature_logs_users_recorded_by",
                        column: x => x.recorded_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateTable(
                name: "stock_count_items",
                columns: table => new
                {
                    item_id = table.Column<Guid>(type: "uuid", nullable: false),
                    stock_count_id = table.Column<Guid>(type: "uuid", nullable: false),
                    bag_id = table.Column<Guid>(type: "uuid", nullable: true),
                    barcode = table.Column<string>(type: "character varying(50)", maxLength: 50, nullable: false),
                    expected_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    actual_location_id = table.Column<Guid>(type: "uuid", nullable: true),
                    match_status = table.Column<string>(type: "text", nullable: false),
                    scanned_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    scanned_by = table.Column<Guid>(type: "uuid", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_stock_count_items", x => x.item_id);
                    table.ForeignKey(
                        name: "FK_stock_count_items_blood_bags_bag_id",
                        column: x => x.bag_id,
                        principalTable: "blood_bags",
                        principalColumn: "bag_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_stock_count_items_stock_count_sessions_stock_count_id",
                        column: x => x.stock_count_id,
                        principalTable: "stock_count_sessions",
                        principalColumn: "stock_count_id",
                        onDelete: ReferentialAction.Cascade);
                    table.ForeignKey(
                        name: "FK_stock_count_items_storage_locations_actual_location_id",
                        column: x => x.actual_location_id,
                        principalTable: "storage_locations",
                        principalColumn: "location_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_stock_count_items_storage_locations_expected_location_id",
                        column: x => x.expected_location_id,
                        principalTable: "storage_locations",
                        principalColumn: "location_id",
                        onDelete: ReferentialAction.SetNull);
                    table.ForeignKey(
                        name: "FK_stock_count_items_users_scanned_by",
                        column: x => x.scanned_by,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_blood_test_results_approved_by",
                table: "blood_test_results",
                column: "approved_by");

            migrationBuilder.CreateIndex(
                name: "IX_blood_test_results_double_checked_by",
                table: "blood_test_results",
                column: "double_checked_by");

            migrationBuilder.CreateIndex(
                name: "IX_blood_disposal_records_disposed_by",
                table: "blood_disposal_records",
                column: "disposed_by");

            migrationBuilder.CreateIndex(
                name: "idx_blood_bags_din",
                table: "blood_bags",
                column: "din");

            migrationBuilder.CreateIndex(
                name: "IX_blood_bags_confirmatory_typed_by",
                table: "blood_bags",
                column: "confirmatory_typed_by");

            migrationBuilder.CreateIndex(
                name: "IX_blood_bags_final_label_printed_by",
                table: "blood_bags",
                column: "final_label_printed_by");

            migrationBuilder.CreateIndex(
                name: "IX_blood_bags_release_approved_by",
                table: "blood_bags",
                column: "release_approved_by");

            migrationBuilder.CreateIndex(
                name: "idx_cold_chain_incidents_location_status",
                table: "cold_chain_excursion_incidents",
                columns: new[] { "location_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_cold_chain_excursion_incidents_reported_by",
                table: "cold_chain_excursion_incidents",
                column: "reported_by");

            migrationBuilder.CreateIndex(
                name: "IX_cold_chain_excursion_incidents_resolved_by",
                table: "cold_chain_excursion_incidents",
                column: "resolved_by");

            migrationBuilder.CreateIndex(
                name: "ux_cold_chain_incidents_code",
                table: "cold_chain_excursion_incidents",
                column: "incident_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_component_pool_mappings_created_by",
                table: "component_pool_mappings",
                column: "created_by");

            migrationBuilder.CreateIndex(
                name: "IX_component_pool_mappings_source_bag_id",
                table: "component_pool_mappings",
                column: "source_bag_id");

            migrationBuilder.CreateIndex(
                name: "ux_component_pool_mappings_pair",
                table: "component_pool_mappings",
                columns: new[] { "pooled_bag_id", "source_bag_id" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_label_print_logs_bag_printed",
                table: "label_print_logs",
                columns: new[] { "bag_id", "printed_at" });

            migrationBuilder.CreateIndex(
                name: "IX_label_print_logs_printed_by",
                table: "label_print_logs",
                column: "printed_by");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_actual_location_id",
                table: "stock_count_items",
                column: "actual_location_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_bag_id",
                table: "stock_count_items",
                column: "bag_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_expected_location_id",
                table: "stock_count_items",
                column: "expected_location_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_items_scanned_by",
                table: "stock_count_items",
                column: "scanned_by");

            migrationBuilder.CreateIndex(
                name: "ux_stock_count_items_session_barcode",
                table: "stock_count_items",
                columns: new[] { "stock_count_id", "barcode" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_stock_count_sessions_status_started",
                table: "stock_count_sessions",
                columns: new[] { "status", "started_at" });

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_sessions_completed_by",
                table: "stock_count_sessions",
                column: "completed_by");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_sessions_location_id",
                table: "stock_count_sessions",
                column: "location_id");

            migrationBuilder.CreateIndex(
                name: "IX_stock_count_sessions_started_by",
                table: "stock_count_sessions",
                column: "started_by");

            migrationBuilder.CreateIndex(
                name: "ux_stock_count_sessions_code",
                table: "stock_count_sessions",
                column: "session_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "idx_storage_temp_logs_location_recorded",
                table: "storage_temperature_logs",
                columns: new[] { "location_id", "recorded_at" });

            migrationBuilder.CreateIndex(
                name: "IX_storage_temperature_logs_recorded_by",
                table: "storage_temperature_logs",
                column: "recorded_by");

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bags_users_confirmatory_typed_by",
                table: "blood_bags",
                column: "confirmatory_typed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bags_users_final_label_printed_by",
                table: "blood_bags",
                column: "final_label_printed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bags_users_release_approved_by",
                table: "blood_bags",
                column: "release_approved_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_disposal_records_users_disposed_by",
                table: "blood_disposal_records",
                column: "disposed_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_test_results_users_approved_by",
                table: "blood_test_results",
                column: "approved_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_test_results_users_double_checked_by",
                table: "blood_test_results",
                column: "double_checked_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_blood_bags_users_confirmatory_typed_by",
                table: "blood_bags");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_bags_users_final_label_printed_by",
                table: "blood_bags");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_bags_users_release_approved_by",
                table: "blood_bags");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_disposal_records_users_disposed_by",
                table: "blood_disposal_records");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_test_results_users_approved_by",
                table: "blood_test_results");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_test_results_users_double_checked_by",
                table: "blood_test_results");

            migrationBuilder.DropTable(
                name: "cold_chain_excursion_incidents");

            migrationBuilder.DropTable(
                name: "component_pool_mappings");

            migrationBuilder.DropTable(
                name: "label_print_logs");

            migrationBuilder.DropTable(
                name: "stock_count_items");

            migrationBuilder.DropTable(
                name: "storage_temperature_logs");

            migrationBuilder.DropTable(
                name: "stock_count_sessions");

            migrationBuilder.DropIndex(
                name: "IX_blood_test_results_approved_by",
                table: "blood_test_results");

            migrationBuilder.DropIndex(
                name: "IX_blood_test_results_double_checked_by",
                table: "blood_test_results");

            migrationBuilder.DropIndex(
                name: "IX_blood_disposal_records_disposed_by",
                table: "blood_disposal_records");

            migrationBuilder.DropIndex(
                name: "idx_blood_bags_din",
                table: "blood_bags");

            migrationBuilder.DropIndex(
                name: "IX_blood_bags_confirmatory_typed_by",
                table: "blood_bags");

            migrationBuilder.DropIndex(
                name: "IX_blood_bags_final_label_printed_by",
                table: "blood_bags");

            migrationBuilder.DropIndex(
                name: "IX_blood_bags_release_approved_by",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_lab_confirmed_blood_group",
                table: "donors");

            migrationBuilder.DropColumn(
                name: "abo_forward",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "abo_reverse",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "approved_at",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "approved_by",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "din",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "double_checked_by",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "has_blood_group_discrepancy",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "iqc_passed",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "malaria_result",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "nat_hbv",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "nat_hcv",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "nat_hiv",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "sample_retention_until",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "sco_value",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "serum_sample_location",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "weak_d_result",
                table: "blood_test_results");

            migrationBuilder.DropColumn(
                name: "disposal_method",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "disposed_at",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "disposed_by",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "execution_notes",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "waste_handover_doc_no",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "witness_name",
                table: "blood_disposal_records");

            migrationBuilder.DropColumn(
                name: "anticoagulant_type",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "block_reason_code",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "confirmatory_typed_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "confirmatory_typed_by",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "din",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "division_code",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "empty_bag_disposed_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "external_din",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "external_product_code",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "final_label_printed_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "final_label_printed_by",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "intake_inspection_note",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "irradiated_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_confirmatory_typed",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_external",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_lab_confirmed_blood_group",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_thawed",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "is_tti_blocked",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "isbt_product_code",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "label_stage",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "original_expired_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "received_temperature",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "release_approved_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "release_approved_by",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "thawed_at",
                table: "blood_bags");

            migrationBuilder.DropColumn(
                name: "washed_at",
                table: "blood_bags");
        }
    }
}
