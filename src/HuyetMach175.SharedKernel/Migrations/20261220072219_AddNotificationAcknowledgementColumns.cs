using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddNotificationAcknowledgementColumns : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "idx_notification_recipient_unread",
                table: "notification");

            migrationBuilder.AddColumn<DateTime>(
                name: "acknowledged_at",
                table: "notification",
                type: "timestamp with time zone",
                nullable: true);

            migrationBuilder.AddColumn<Guid>(
                name: "acknowledged_by",
                table: "notification",
                type: "uuid",
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "requires_ack",
                table: "notification",
                type: "boolean",
                nullable: false,
                defaultValue: false);

            migrationBuilder.CreateIndex(
                name: "idx_notification_recipient_unacked",
                table: "notification",
                columns: new[] { "recipient_user_id", "created_at" },
                descending: new[] { false, true },
                filter: "requires_ack = TRUE AND acknowledged_at IS NULL");

            migrationBuilder.CreateIndex(
                name: "IX_notification_acknowledged_by",
                table: "notification",
                column: "acknowledged_by");

            migrationBuilder.AddForeignKey(
                name: "FK_notification_users_acknowledged_by",
                table: "notification",
                column: "acknowledged_by",
                principalTable: "users",
                principalColumn: "user_id",
                onDelete: ReferentialAction.SetNull);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey(
                name: "FK_notification_users_acknowledged_by",
                table: "notification");

            migrationBuilder.DropIndex(
                name: "idx_notification_recipient_unacked",
                table: "notification");

            migrationBuilder.DropIndex(
                name: "IX_notification_acknowledged_by",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "acknowledged_at",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "acknowledged_by",
                table: "notification");

            migrationBuilder.DropColumn(
                name: "requires_ack",
                table: "notification");

            migrationBuilder.CreateIndex(
                name: "idx_notification_recipient_unread",
                table: "notification",
                columns: new[] { "recipient_user_id", "created_at" },
                descending: new[] { false, true },
                filter: "is_read = FALSE");
        }
    }
}
