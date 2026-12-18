using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class HardenAuditLogsAndImmutability : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_blood_bag_status_logs_blood_bags_bag_id",
                table: "blood_bag_status_logs");

            migrationBuilder.AlterColumn<string>(
                name: "notes",
                table: "blood_bag_status_logs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "reason_code",
                table: "blood_bag_status_logs",
                type: "character varying(50)",
                maxLength: 50,
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "temperature",
                table: "blood_bag_status_logs",
                type: "numeric(5,2)",
                precision: 5,
                scale: 2,
                nullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "change_reason",
                table: "audit_logs",
                type: "character varying(1000)",
                maxLength: 1000,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(255)",
                oldMaxLength: 255,
                oldNullable: true);

            migrationBuilder.AddColumn<string>(
                name: "correlation_id",
                table: "audit_logs",
                type: "character varying(64)",
                maxLength: 64,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "idx_audit_logs_correlation_id",
                table: "audit_logs",
                column: "correlation_id",
                filter: "correlation_id IS NOT NULL");

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bag_status_logs_blood_bags_bag_id",
                table: "blood_bag_status_logs",
                column: "bag_id",
                principalTable: "blood_bags",
                principalColumn: "bag_id",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.Sql(@"
CREATE OR REPLACE FUNCTION prevent_immutable_log_mutation()
RETURNS trigger AS $$
BEGIN
    RAISE EXCEPTION 'Bang % la nhat ky bat bien (append-only), khong cho phep % ban ghi.', TG_TABLE_NAME, TG_OP;
END;
$$ LANGUAGE plpgsql;

DROP TRIGGER IF EXISTS trg_audit_logs_immutable ON audit_logs;
CREATE TRIGGER trg_audit_logs_immutable
BEFORE UPDATE OR DELETE ON audit_logs
FOR EACH ROW EXECUTE FUNCTION prevent_immutable_log_mutation();

DROP TRIGGER IF EXISTS trg_blood_bag_status_logs_immutable ON blood_bag_status_logs;
CREATE TRIGGER trg_blood_bag_status_logs_immutable
BEFORE UPDATE OR DELETE ON blood_bag_status_logs
FOR EACH ROW EXECUTE FUNCTION prevent_immutable_log_mutation();
");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.Sql(@"
DROP TRIGGER IF EXISTS trg_blood_bag_status_logs_immutable ON blood_bag_status_logs;
DROP TRIGGER IF EXISTS trg_audit_logs_immutable ON audit_logs;
DROP FUNCTION IF EXISTS prevent_immutable_log_mutation();
");

            migrationBuilder.DropForeignKey(
                name: "FK_blood_bag_status_logs_blood_bags_bag_id",
                table: "blood_bag_status_logs");

            migrationBuilder.DropIndex(
                name: "idx_audit_logs_correlation_id",
                table: "audit_logs");

            migrationBuilder.DropColumn(
                name: "reason_code",
                table: "blood_bag_status_logs");

            migrationBuilder.DropColumn(
                name: "temperature",
                table: "blood_bag_status_logs");

            migrationBuilder.DropColumn(
                name: "correlation_id",
                table: "audit_logs");

            migrationBuilder.AlterColumn<string>(
                name: "notes",
                table: "blood_bag_status_logs",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AlterColumn<string>(
                name: "change_reason",
                table: "audit_logs",
                type: "character varying(255)",
                maxLength: 255,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "character varying(1000)",
                oldMaxLength: 1000,
                oldNullable: true);

            migrationBuilder.AddForeignKey(
                name: "FK_blood_bag_status_logs_blood_bags_bag_id",
                table: "blood_bag_status_logs",
                column: "bag_id",
                principalTable: "blood_bags",
                principalColumn: "bag_id",
                onDelete: ReferentialAction.Cascade);
        }
    }
}
