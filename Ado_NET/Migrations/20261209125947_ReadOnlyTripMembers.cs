using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Kpz.Lab2.Migrations
{
    /// <inheritdoc />
    public partial class ReadOnlyTripMembers : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers",
                sql: "[Role] IN ('Owner', 'Participant', 'Observer')");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers");

            migrationBuilder.AddCheckConstraint(
                name: "CK_TripMembers_Role",
                table: "TripMembers",
                sql: "[Role] IN ('Owner', 'Participant')");
        }
    }
}
