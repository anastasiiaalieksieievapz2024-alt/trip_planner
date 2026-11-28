using Kpz.Lab2.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kpz.Lab2.Migrations;

[DbContext(typeof(KpzDbContext))]
[Migration("20261118170000_AddRoutes")]
public sealed class AddRoutes : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "Routes",
            columns: table => new
            {
                RouteId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                OwnerId = table.Column<int>(type: "int", nullable: false),
                Name = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                IsShared = table.Column<bool>(type: "bit", nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()")
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_Routes", x => x.RouteId);
                table.ForeignKey("FK_Routes_Users_OwnerId", x => x.OwnerId, "Users", "UserId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "RoutePoints",
            columns: table => new
            {
                RoutePointId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                RouteId = table.Column<int>(type: "int", nullable: false),
                ItineraryItemTypeId = table.Column<int>(type: "int", nullable: false),
                Sequence = table.Column<int>(type: "int", nullable: false),
                Title = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                Description = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                StartDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                EndDateTime = table.Column<DateTime>(type: "datetime2", nullable: false),
                Address = table.Column<string>(type: "nvarchar(400)", maxLength: 400, nullable: true),
                Latitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true),
                Longitude = table.Column<decimal>(type: "decimal(9,6)", precision: 9, scale: 6, nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RoutePoints", x => x.RoutePointId);
                table.CheckConstraint("CK_RoutePoints_DateRange", "[EndDateTime] >= [StartDateTime]");
                table.ForeignKey("FK_RoutePoints_Routes_RouteId", x => x.RouteId, "Routes", "RouteId", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_RoutePoints_ItineraryItemTypes_TypeId", x => x.ItineraryItemTypeId, "ItineraryItemTypes", "ItineraryItemTypeId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.AddColumn<int>(name: "SourceRouteId", table: "Trips", type: "int", nullable: true);
        migrationBuilder.CreateIndex("IX_Routes_IsShared_CreatedAt", "Routes", new[] { "IsShared", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_Routes_OwnerId", "Routes", "OwnerId");
        migrationBuilder.CreateIndex("IX_RoutePoints_RouteId", "RoutePoints", "RouteId");
        migrationBuilder.CreateIndex("IX_RoutePoints_ItineraryItemTypeId", "RoutePoints", "ItineraryItemTypeId");
        migrationBuilder.CreateIndex("UX_RoutePoints_RouteId_Sequence", "RoutePoints", new[] { "RouteId", "Sequence" }, unique: true);
        migrationBuilder.CreateIndex("IX_Trips_SourceRouteId", "Trips", "SourceRouteId");
        migrationBuilder.AddForeignKey("FK_Trips_Routes_SourceRouteId", "Trips", "SourceRouteId", "Routes", principalColumn: "RouteId", onDelete: ReferentialAction.SetNull);
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Trips_Routes_SourceRouteId", "Trips");
        migrationBuilder.DropTable("RoutePoints");
        migrationBuilder.DropTable("Routes");
        migrationBuilder.DropIndex("IX_Trips_SourceRouteId", "Trips");
        migrationBuilder.DropColumn("SourceRouteId", "Trips");
    }
}
