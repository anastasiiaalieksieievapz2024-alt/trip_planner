using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kpz.Lab2.Migrations
{
    /// <inheritdoc />
    public partial class IsolateTripRoutesAndAccess : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropForeignKey("FK_Routes_Trips_TripId", "Routes");
            migrationBuilder.DropForeignKey(
                name: "FK_ItineraryItemComments_Routes_RouteId",
                table: "ItineraryItemComments");

            migrationBuilder.DropForeignKey(
                name: "FK_ItineraryItemComments_Trips_TripId",
                table: "ItineraryItemComments");

            migrationBuilder.DropForeignKey(
                name: "FK_RouteComments_Trips_TripId",
                table: "RouteComments");

            migrationBuilder.DropForeignKey(
                name: "FK_Routes_Routes_SourceRouteId",
                table: "Routes");

            migrationBuilder.DropForeignKey(
                name: "FK_Trips_Routes_RouteId",
                table: "Trips");

            migrationBuilder.DropForeignKey(
                name: "FK_Trips_Routes_SourceRouteId",
                table: "Trips");

            migrationBuilder.DropIndex(
                name: "UX_Trips_RouteId",
                table: "Trips");

            migrationBuilder.DropIndex(
                name: "IX_Routes_SourceRouteId",
                table: "Routes");

            migrationBuilder.DropIndex(
                name: "IX_Routes_TripId",
                table: "Routes");

            migrationBuilder.DropIndex(
                name: "IX_RouteComments_TripId",
                table: "RouteComments");

            migrationBuilder.DropIndex(
                name: "IX_ItineraryItemComments_RouteId",
                table: "ItineraryItemComments");

            migrationBuilder.DropIndex(
                name: "IX_ItineraryItemComments_TripId",
                table: "ItineraryItemComments");

            migrationBuilder.AddColumn<int>(
                name: "RouteSequence", table: "ItineraryItems", type: "int", nullable: true);

            migrationBuilder.Sql("""
                EXEC(N'UPDATE r SET TripId = t.TripId
                FROM dbo.Routes r JOIN dbo.Trips t ON t.RouteId = r.RouteId
                WHERE r.TripId IS NULL;

                UPDATE t SET SourceRouteId = r.SourceRouteId
                FROM dbo.Trips t JOIN dbo.Routes r ON t.RouteId = r.RouteId AND r.TripId = t.TripId
                WHERE t.SourceRouteId IS NULL AND r.SourceRouteId <> r.RouteId;

                WITH RankedRoutes AS (
                    SELECT r.RouteId, ROW_NUMBER() OVER (
                        PARTITION BY r.TripId ORDER BY CASE WHEN r.RouteId = t.RouteId THEN 0 ELSE 1 END, r.RouteId
                    ) AS Position
                    FROM dbo.Routes r JOIN dbo.Trips t ON t.TripId = r.TripId
                )
                UPDATE r SET TripId = NULL, IsShared = 0
                FROM dbo.Routes r JOIN RankedRoutes ranked ON r.RouteId = ranked.RouteId
                WHERE ranked.Position > 1;

                UPDATE t SET SourceRouteId = NULL
                FROM dbo.Trips t JOIN dbo.Routes r ON r.RouteId = t.SourceRouteId
                WHERE r.TripId IS NOT NULL;

                INSERT dbo.Routes (TripId, OwnerId, Name, Description, IsShared)
                SELECT t.TripId, t.OwnerId, t.TripName, t.Description, 0 FROM dbo.Trips t
                WHERE NOT EXISTS (SELECT 1 FROM dbo.Routes r WHERE r.TripId = t.TripId);

                INSERT dbo.ItineraryItems
                    (TripId, ItineraryItemTypeId, Title, Description, StartDateTime, EndDateTime, Address, Latitude, Longitude, RouteSequence)
                SELECT r.TripId, p.ItineraryItemTypeId, p.Title, p.Description, p.StartDateTime, p.EndDateTime,
                       p.Address, p.Latitude, p.Longitude, p.Sequence
                FROM dbo.RoutePoints p JOIN dbo.Routes r ON r.RouteId = p.RouteId
                WHERE r.TripId IS NOT NULL
                  AND NOT EXISTS (SELECT 1 FROM dbo.ItineraryItems i WHERE i.TripId = r.TripId);

                UPDATE m SET Role = CASE WHEN m.UserId = t.OwnerId THEN N''Owner'' ELSE N''Participant'' END
                FROM dbo.TripMembers m JOIN dbo.Trips t ON t.TripId = m.TripId;

                INSERT dbo.TripMembers (TripId, UserId, Role)
                SELECT TripId, OwnerId, N''Owner'' FROM dbo.Trips t
                WHERE NOT EXISTS (
                    SELECT 1 FROM dbo.TripMembers m WHERE m.TripId = t.TripId AND m.UserId = t.OwnerId
                );');
                """);

            migrationBuilder.DropColumn(
                name: "RouteId",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "SourceRouteId",
                table: "Routes");

            migrationBuilder.DropColumn(
                name: "TripId",
                table: "RouteComments");

            migrationBuilder.DropColumn(
                name: "RouteId",
                table: "ItineraryItemComments");

            migrationBuilder.DropColumn(
                name: "TripId",
                table: "ItineraryItemComments");

            migrationBuilder.DropIndex("UX_Users_Auth0Subject", "Users");
            migrationBuilder.AlterColumn<string>(
                name: "Auth0Subject",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                collation: "Latin1_General_100_BIN2",
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true);
            migrationBuilder.CreateIndex("UX_Users_Auth0Subject", "Users", "Auth0Subject", unique: true, filter: "[Auth0Subject] IS NOT NULL");

            migrationBuilder.AddColumn<bool>(
                name: "IsPublic",
                table: "Trips",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AlterColumn<int>(
                name: "ItineraryItemId",
                table: "ItineraryItemComments",
                type: "int",
                nullable: true,
                oldClrType: typeof(int),
                oldType: "int");

            migrationBuilder.AddColumn<int>(
                name: "RoutePointId",
                table: "ItineraryItemComments",
                type: "int",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_TripMembers_TripId_Owner",
                table: "TripMembers",
                column: "TripId",
                unique: true,
                filter: "[Role] = N'Owner'");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers",
                sql: "[Role] IN ('Owner', 'Participant')");

            migrationBuilder.CreateIndex(
                name: "UX_Routes_TripId",
                table: "Routes",
                column: "TripId",
                unique: true,
                filter: "[TripId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_ItineraryItemComments_RoutePointId",
                table: "ItineraryItemComments",
                column: "RoutePointId");

            migrationBuilder.AddCheckConstraint(
                name: "CK_ItineraryItemComments_Target",
                table: "ItineraryItemComments",
                sql: "([ItineraryItemId] IS NULL AND [RoutePointId] IS NOT NULL) OR ([ItineraryItemId] IS NOT NULL AND [RoutePointId] IS NULL)");

            migrationBuilder.AddForeignKey(
                name: "FK_ItineraryItemComments_RoutePoints_RoutePointId",
                table: "ItineraryItemComments",
                column: "RoutePointId",
                principalTable: "RoutePoints",
                principalColumn: "RoutePointId");

            migrationBuilder.AddForeignKey("FK_Routes_Trips_TripId", "Routes", "TripId", "Trips", principalColumn: "TripId", onDelete: ReferentialAction.Cascade);

            migrationBuilder.AddForeignKey(
                name: "FK_Trips_Routes_SourceRouteId",
                table: "Trips",
                column: "SourceRouteId",
                principalTable: "Routes",
                principalColumn: "RouteId");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn("RouteSequence", "ItineraryItems");
            migrationBuilder.Sql("""
                IF EXISTS (SELECT 1 FROM dbo.ItineraryItemComments WHERE RoutePointId IS NOT NULL)
                    THROW 51000, 'Restore a backup to downgrade a database with template point comments.', 1;
                """);
            migrationBuilder.DropForeignKey("FK_Routes_Trips_TripId", "Routes");
            migrationBuilder.AddForeignKey("FK_Routes_Trips_TripId", "Routes", "TripId", "Trips", principalColumn: "TripId");
            migrationBuilder.DropForeignKey(
                name: "FK_ItineraryItemComments_RoutePoints_RoutePointId",
                table: "ItineraryItemComments");

            migrationBuilder.DropForeignKey(
                name: "FK_Trips_Routes_SourceRouteId",
                table: "Trips");

            migrationBuilder.DropIndex(
                name: "UX_TripMembers_TripId_Owner",
                table: "TripMembers");

            migrationBuilder.DropCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers");

            migrationBuilder.DropIndex(
                name: "UX_Routes_TripId",
                table: "Routes");

            migrationBuilder.DropIndex(
                name: "IX_ItineraryItemComments_RoutePointId",
                table: "ItineraryItemComments");

            migrationBuilder.DropCheckConstraint(
                name: "CK_ItineraryItemComments_Target",
                table: "ItineraryItemComments");

            migrationBuilder.DropColumn(
                name: "IsPublic",
                table: "Trips");

            migrationBuilder.DropColumn(
                name: "RoutePointId",
                table: "ItineraryItemComments");

            migrationBuilder.DropIndex("UX_Users_Auth0Subject", "Users");
            migrationBuilder.AlterColumn<string>(
                name: "Auth0Subject",
                table: "Users",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true,
                oldClrType: typeof(string),
                oldType: "nvarchar(200)",
                oldMaxLength: 200,
                oldNullable: true,
                oldCollation: "Latin1_General_100_BIN2");
            migrationBuilder.CreateIndex("UX_Users_Auth0Subject", "Users", "Auth0Subject", unique: true, filter: "[Auth0Subject] IS NOT NULL");

            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "Trips",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "SourceRouteId",
                table: "Routes",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TripId",
                table: "RouteComments",
                type: "int",
                nullable: true);

            migrationBuilder.AlterColumn<int>(
                name: "ItineraryItemId",
                table: "ItineraryItemComments",
                type: "int",
                nullable: false,
                defaultValue: 0,
                oldClrType: typeof(int),
                oldType: "int",
                oldNullable: true);

            migrationBuilder.AddColumn<int>(
                name: "RouteId",
                table: "ItineraryItemComments",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "TripId",
                table: "ItineraryItemComments",
                type: "int",
                nullable: true);

            migrationBuilder.Sql("""
                UPDATE t SET RouteId = r.RouteId FROM dbo.Trips t JOIN dbo.Routes r ON r.TripId = t.TripId;
                UPDATE r SET SourceRouteId = t.SourceRouteId FROM dbo.Routes r JOIN dbo.Trips t ON r.TripId = t.TripId;
                UPDATE c SET TripId = r.TripId FROM dbo.RouteComments c JOIN dbo.Routes r ON r.RouteId = c.RouteId;
                UPDATE c SET TripId = i.TripId, RouteId = r.RouteId
                FROM dbo.ItineraryItemComments c JOIN dbo.ItineraryItems i ON i.ItemId = c.ItineraryItemId
                LEFT JOIN dbo.Routes r ON r.TripId = i.TripId;
                IF EXISTS (SELECT 1 FROM dbo.ItineraryItemComments WHERE RouteId IS NULL)
                    THROW 51000, 'Restore a backup to downgrade comments on trips with a deleted route.', 1;
                """);
            migrationBuilder.AlterColumn<int>("RouteId", "ItineraryItemComments", type: "int",
                nullable: false, oldClrType: typeof(int), oldType: "int", oldNullable: true);

            migrationBuilder.CreateIndex(
                name: "UX_Trips_RouteId",
                table: "Trips",
                column: "RouteId",
                unique: true,
                filter: "[RouteId] IS NOT NULL");

            migrationBuilder.CreateIndex(
                name: "IX_Routes_SourceRouteId",
                table: "Routes",
                column: "SourceRouteId");

            migrationBuilder.CreateIndex(
                name: "IX_Routes_TripId",
                table: "Routes",
                column: "TripId");

            migrationBuilder.CreateIndex(
                name: "IX_RouteComments_TripId",
                table: "RouteComments",
                column: "TripId");

            migrationBuilder.CreateIndex(
                name: "IX_ItineraryItemComments_RouteId",
                table: "ItineraryItemComments",
                column: "RouteId");

            migrationBuilder.CreateIndex(
                name: "IX_ItineraryItemComments_TripId",
                table: "ItineraryItemComments",
                column: "TripId");

            migrationBuilder.AddForeignKey(
                name: "FK_ItineraryItemComments_Routes_RouteId",
                table: "ItineraryItemComments",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "RouteId");

            migrationBuilder.AddForeignKey(
                name: "FK_ItineraryItemComments_Trips_TripId",
                table: "ItineraryItemComments",
                column: "TripId",
                principalTable: "Trips",
                principalColumn: "TripId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_RouteComments_Trips_TripId",
                table: "RouteComments",
                column: "TripId",
                principalTable: "Trips",
                principalColumn: "TripId",
                onDelete: ReferentialAction.Restrict);

            migrationBuilder.AddForeignKey(
                name: "FK_Routes_Routes_SourceRouteId",
                table: "Routes",
                column: "SourceRouteId",
                principalTable: "Routes",
                principalColumn: "RouteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Trips_Routes_RouteId",
                table: "Trips",
                column: "RouteId",
                principalTable: "Routes",
                principalColumn: "RouteId");

            migrationBuilder.AddForeignKey(
                name: "FK_Trips_Routes_SourceRouteId",
                table: "Trips",
                column: "SourceRouteId",
                principalTable: "Routes",
                principalColumn: "RouteId",
                onDelete: ReferentialAction.SetNull);
        }
    }
}
