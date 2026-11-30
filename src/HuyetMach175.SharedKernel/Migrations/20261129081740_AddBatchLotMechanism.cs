using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddBatchLotMechanism : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "blood_return_batch_id",
                table: "blood_returns",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<DateTime>(
                name: "dispatched_at",
                table: "blood_handover_sessions",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "dispatched_by",
                table: "blood_handover_sessions",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "notes",
                table: "blood_handover_sessions",
                type: "character varying(500)",
                maxLength: 500,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "is_scanned_at_dispatch",
                table: "blood_handover_session_items",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<DateTime>(
                name: "scanned_at",
                table: "blood_handover_session_items",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.CreateTable(
                name: "blood_return_batches",
                columns: table => new
                {
                    return_batch_id = table.Column<Guid>(type: "uuid", nullable: false),
                    batch_code = table.Column<string>(type: "character varying(30)", maxLength: 30, nullable: false),
                    department_id = table.Column<Guid>(type: "uuid", nullable: false),
                    status = table.Column<string>(type: "text", nullable: false),
                    created_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    created_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: false),
                    dispatched_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    dispatched_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    received_by_user_id = table.Column<Guid>(type: "uuid", nullable: true),
                    received_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    completed_at = table.Column<DateTime>(type: "timestamp with time zone", nullable: true),
                    notes = table.Column<string>(type: "character varying(500)", maxLength: 500, nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_blood_return_batches", x => x.return_batch_id);
                    table.ForeignKey(
                        name: "FK_blood_return_batches_departments_department_id",
                        column: x => x.department_id,
                        principalTable: "departments",
                        principalColumn: "department_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_blood_return_batches_users_created_by_user_id",
                        column: x => x.created_by_user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_blood_return_batches_users_dispatched_by_user_id",
                        column: x => x.dispatched_by_user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                    table.ForeignKey(
                        name: "FK_blood_return_batches_users_received_by_user_id",
                        column: x => x.received_by_user_id,
                        principalTable: "users",
                        principalColumn: "user_id",
                        onDelete: ReferentialAction.Restrict);
                });

            migrationBuilder.CreateIndex(
                name: "IX_blood_returns_blood_return_batch_id",
                table: "blood_returns",
                column: "blood_return_batch_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_handover_sessions_dispatched_by",
                table: "blood_handover_sessions",
                column: "dispatched_by");

            migrationBuilder.CreateIndex(
                name: "idx_blood_return_batches_dept_status",
                table: "blood_return_batches",
                columns: new[] { "department_id", "status" });

            migrationBuilder.CreateIndex(
                name: "IX_blood_return_batches_batch_code",
                table: "blood_return_batches",
                column: "batch_code",
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_blood_return_batches_created_by_user_id",
                table: "blood_return_batches",
                column: "created_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_return_batches_dispatched_by_user_id",
                table: "blood_return_batches",
                column: "dispatched_by_user_id");

            migrationBuilder.CreateIndex(
                name: "IX_blood_return_batches_received_by_user_id",
                table: "blood_return_batches",
                column: "received_by_user_id");

            migrationBuilder.AddForeignKey(
                name: "FK_blood_handover_sessions_users_dispatched_by",
                table: "blood_handover_sessions",
                column: "dispatched_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_returns_blood_return_batches_blood_return_batch_id",
                table: "blood_returns",
                column: "blood_return_batch_id",
                principalTable: "blood_return_batches",
                principalColumn: "return_batch_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql("""
                UPDATE blood_handover_sessions
                SET status = 'DISPATCHED',
                    dispatched_by = COALESCE(dispatched_by, initiated_by),
                    dispatched_at = COALESCE(dispatched_at, created_at)
                WHERE status = 'PENDING';

                UPDATE blood_handover_sessions
                SET status = 'RECEIVED',
                    dispatched_by = COALESCE(dispatched_by, initiated_by),
                    dispatched_at = COALESCE(dispatched_at, created_at)
                WHERE status = 'CONFIRMED';

                UPDATE blood_handover_session_items i
                SET is_scanned_at_dispatch = TRUE,
                    scanned_at = COALESCE(i.scanned_at, s.dispatched_at, s.created_at)
                FROM blood_handover_sessions s
                WHERE i.handover_session_id = s.handover_session_id
                  AND s.status IN ('DISPATCHED', 'RECEIVED');
                """);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql("""
                UPDATE blood_handover_sessions
                SET status = 'PENDING'
                WHERE status IN ('PREPARING', 'DISPATCHED');

                UPDATE blood_handover_sessions
                SET status = 'CONFIRMED'
                WHERE status = 'RECEIVED';
                """);

            migrationBuilder.DropForeignKey(
                name: "FK_blood_handover_sessions_users_dispatched_by",
                table: "blood_handover_sessions");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_returns_blood_return_batches_blood_return_batch_id",
                table: "blood_returns");

            migrationBuilder.DropTable(
                name: "blood_return_batches");

            migrationBuilder.DropIndex(
                name: "IX_blood_returns_blood_return_batch_id",
                table: "blood_returns");

            migrationBuilder.DropIndex(
                name: "IX_blood_handover_sessions_dispatched_by",
                table: "blood_handover_sessions");

            migrationBuilder.DropColumn(
                name: "blood_return_batch_id",
                table: "blood_returns");

            migrationBuilder.DropColumn(
                name: "dispatched_at",
                table: "blood_handover_sessions");

            migrationBuilder.DropColumn(
                name: "dispatched_by",
                table: "blood_handover_sessions");

            migrationBuilder.DropColumn(
                name: "notes",
                table: "blood_handover_sessions");

            migrationBuilder.DropColumn(
                name: "is_scanned_at_dispatch",
                table: "blood_handover_session_items");

            migrationBuilder.DropColumn(
                name: "scanned_at",
                table: "blood_handover_session_items");
        }
    }
}
