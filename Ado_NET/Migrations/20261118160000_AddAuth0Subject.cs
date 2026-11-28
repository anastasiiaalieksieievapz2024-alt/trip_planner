using Microsoft.EntityFrameworkCore.Infrastructure;
using Microsoft.EntityFrameworkCore.Migrations;
using Kpz.Lab2.Data;

#nullable disable

namespace Kpz.Lab2.Migrations;

[DbContext(typeof(KpzDbContext))]
[Migration("20261118160000_AddAuth0Subject")]
public sealed class AddAuth0Subject : Migration
{
    protected override void Up(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.AddColumn<string>(
            name: "Auth0Subject", table: "Users", type: "nvarchar(200)", maxLength: 200,
            nullable: true);

        migrationBuilder.CreateIndex(
            name: "UX_Users_Auth0Subject", table: "Users", column: "Auth0Subject",
            unique: true, filter: "[Auth0Subject] IS NOT NULL");
    }

    protected override void Down(MigrationBuilder migrationBuilder)
    {
        migrationBuilder.DropIndex(name: "UX_Users_Auth0Subject", table: "Users");
        migrationBuilder.DropColumn(name: "Auth0Subject", table: "Users");
    }
}
