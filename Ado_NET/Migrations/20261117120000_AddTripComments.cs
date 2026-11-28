using Microsoft.EntityFrameworkCore.Migrations;

namespace Kpz.Lab2.Migrations;

public sealed partial class AddTripComments : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.CreateTable(
            name: "TripComments",
            columns: table => new
            {
                TripCommentId = table.Column<int>(type: "int", nullable: false)
                    .Annotation("SqlServer:Identity", "1, 1"),
                TripId = table.Column<int>(type: "int", nullable: false),
                UserId = table.Column<int>(type: "int", nullable: false),
                Content = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                CreatedAt = table.Column<DateTime>(type: "datetime2", nullable: false, defaultValueSql: "SYSUTCDATETIME()"),
                UpdatedAt = table.Column<DateTime>(type: "datetime2", nullable: true)
            },
            constraints: table =>
            {
                table.PrimaryKey("PK_TripComments", x => x.TripCommentId);
                table.ForeignKey(name: "FK_TripComments_Trips_TripId", column: x => x.TripId,
                    principalTable: "Trips", principalColumn: "TripId", onDelete: ReferentialAction.Cascade);
                table.ForeignKey(name: "FK_TripComments_Users_UserId", column: x => x.UserId,
                    principalTable: "Users", principalColumn: "UserId", onDelete: ReferentialAction.Restrict);
            });

        migrationBuilder.CreateIndex("IX_TripComments_TripId_CreatedAt", "TripComments", new[] { "TripId", "CreatedAt" });
        migrationBuilder.CreateIndex("IX_TripComments_UserId", "TripComments", "UserId");
    }

    protected override void Down(MigrationBuilder migrationBuilder) => migrationBuilder.DropTable(name: "TripComments");
}
