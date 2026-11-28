using Kpz.Lab2.Data;
using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kpz.Lab2.Migrations;

[DbContext(typeof(KpzDbContext))]
[Migration("20261118180000_AddCommentsAndRouteCopies")]
public sealed class AddCommentsAndRouteCopies : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<int>(name: "TripId", table: "Routes", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "SourceRouteId", table: "Routes", type: "int", nullable: true);
        migrationBuilder.AddColumn<int>(name: "RouteId", table: "Trips", type: "int", nullable: true);

        migrationBuilder.CreateTable(
            name: "RouteComments",
            columns: table => new
            {
                RouteCommentId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                TripId = table.Column<int>(type: "int", nullable: true),
                RouteId = table.Column<int>(type: "int", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_RouteComments", x => x.RouteCommentId);
                table.ForeignKey("FK_RouteComments_Trips_TripId", x => x.TripId, "Trips", "TripId", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_RouteComments_Routes_RouteId", x => x.RouteId, "Routes", "RouteId", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_RouteComments_Users_UserId", x => x.UserId, "Users", "UserId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateTable(
            name: "ItineraryItemComments",
            columns: table => new
            {
                ItineraryItemCommentId = table.Column<int>(type: "int", nullable: false).Annotation("SqlServer:Identity", "1, 1"),
                TripId = table.Column<int>(type: "int", nullable: true),
                RouteId = table.Column<int>(type: "int", nullable: false),
                ItineraryItemId = table.Column<int>(type: "int", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_ItineraryItemComments", x => x.ItineraryItemCommentId);
                table.ForeignKey("FK_ItineraryItemComments_Trips_TripId", x => x.TripId, "Trips", "TripId", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ItineraryItemComments_Routes_RouteId", x => x.RouteId, "Routes", "RouteId", onDelete: ReferentialAction.Restrict);
                table.ForeignKey("FK_ItineraryItemComments_ItineraryItems_ItemId", x => x.ItineraryItemId, "ItineraryItems", "ItemId", onDelete: ReferentialAction.Cascade);
                table.ForeignKey("FK_ItineraryItemComments_Users_UserId", x => x.UserId, "Users", "UserId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_Routes_TripId", "Routes", "TripId");
        migrationBuilder.CreateIndex("IX_Routes_SourceRouteId", "Routes", "SourceRouteId");
        migrationBuilder.CreateIndex("IX_RouteComments_RouteId_CreatedAt", "RouteComments", new[] { "RouteId", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_RouteComments_TripId", "RouteComments", "TripId");
        migrationBuilder.CreateIndex("IX_RouteComments_UserId", "RouteComments", "UserId");
        migrationBuilder.CreateIndex("IX_ItineraryItemComments_ItemId_CreatedAt", "ItineraryItemComments", new[] { "ItineraryItemId", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_ItineraryItemComments_RouteId", "ItineraryItemComments", "RouteId");
        migrationBuilder.CreateIndex("IX_ItineraryItemComments_TripId", "ItineraryItemComments", "TripId");
        migrationBuilder.CreateIndex("IX_ItineraryItemComments_UserId", "ItineraryItemComments", "UserId");
        migrationBuilder.CreateIndex("UX_Trips_RouteId", "Trips", "RouteId", unique: true, filter: "[RouteId] IS NOT NULL");

        migrationBuilder.AddForeignKey("FK_Routes_Trips_TripId", "Routes", "TripId", "Trips", principalColumn: "TripId");
        migrationBuilder.AddForeignKey("FK_Routes_Routes_SourceRouteId", "Routes", "SourceRouteId", "Routes", principalColumn: "RouteId");
        migrationBuilder.AddForeignKey("FK_Trips_Routes_RouteId", "Trips", "RouteId", "Routes", principalColumn: "RouteId");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropForeignKey("FK_Trips_Routes_RouteId", "Trips");
        migrationBuilder.DropForeignKey("FK_Routes_Routes_SourceRouteId", "Routes");
        migrationBuilder.DropForeignKey("FK_Routes_Trips_TripId", "Routes");
        migrationBuilder.DropTable("ItineraryItemComments");
        migrationBuilder.DropTable("RouteComments");
        migrationBuilder.DropIndex("IX_Routes_TripId", "Routes");
        migrationBuilder.DropIndex("IX_Routes_SourceRouteId", "Routes");
        migrationBuilder.DropIndex("UX_Trips_RouteId", "Trips");
        migrationBuilder.DropColumn("TripId", "Routes");
        migrationBuilder.DropColumn("SourceRouteId", "Routes");
        migrationBuilder.DropColumn("RouteId", "Trips");
    }
}
