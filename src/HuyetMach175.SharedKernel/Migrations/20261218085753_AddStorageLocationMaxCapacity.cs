using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace HuyetMach175.SharedKernel.Migrations
{
    /// <inheritdoc />
    public partial class AddStorageLocationMaxCapacity : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<int>(
                name: "max_capacity",
                table: "storage_locations",
                type: "integer",
                nullable: true);

            migrationBuilder.AddCheckConstraint(
                name: "ck_storage_locations_max_capacity_positive",
                table: "storage_locations",
                sql: "max_capacity IS NULL OR max_capacity > 0");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "ck_storage_locations_max_capacity_positive",
                table: "storage_locations");

            migrationBuilder.DropColumn(
                name: "max_capacity",
                table: "storage_locations");
        }
    }
}
