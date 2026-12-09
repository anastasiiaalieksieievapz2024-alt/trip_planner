using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kpz.Lab2.Migrations
{
    /// <inheritdoc />
    public partial class TravelWorkspace : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CoverUrl",
                table: "Trips",
                type: "nvarchar(1600)",
                maxLength: 1600,
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "DemoNumber",
                table: "Trips",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Status",
                table: "Trips",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TravelType",
                table: "Trips",
                type: "nvarchar(12)",
                maxLength: 12,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "FileContent",
                table: "TripDocuments",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "TripDocuments",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.AddColumn<bool>(
                name: "IsReady",
                table: "TripDocuments",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "Notes",
                table: "ItineraryItems",
                type: "nvarchar(1000)",
                maxLength: 1000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TransportMode",
                table: "ItineraryItems",
                type: "nvarchar(16)",
                maxLength: 16,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Currency",
                table: "Bookings",
                type: "nvarchar(3)",
                maxLength: 3,
                nullable: true);

            migrationBuilder.AddColumn<byte[]>(
                name: "FileContent",
                table: "Bookings",
                type: "varbinary(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "FileName",
                table: "Bookings",
                type: "nvarchar(255)",
                maxLength: 255,
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_Trips_OwnerId_DemoNumber",
                table: "Trips",
                columns: new[] { "OwnerId", "DemoNumber" },
                unique: true,
                filter: "[DemoNumber] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_Trips_OwnerId_DemoNumber",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "CoverUrl",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "DemoNumber",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "Status",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "TravelType",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "FileContent",
                table: "TripDocuments");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "TripDocuments");

            migrationBuilder.DropColumn(
                name: "IsReady",
                table: "TripDocuments");

            migrationBuilder.DropColumn(
                name: "Notes",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "TransportMode",
                table: "ItineraryItems");

            migrationBuilder.DropColumn(
                name: "Currency",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "FileContent",
                table: "Bookings");

            migrationBuilder.DropColumn(
                name: "FileName",
                table: "Bookings");
        }
    }
}
