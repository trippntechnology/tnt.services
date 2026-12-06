using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TNT.Services.Service.Migrations
{
    /// <inheritdoc />
    public partial class UpdateAnalyticSchema : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<Guid>(
                name: "ApplicationId",
                table: "Analytics",
                type: "TEXT",
                nullable: false,
                defaultValue: new Guid("00000000-0000-0000-0000-000000000000"));

            migrationBuilder.AddColumn<Guid>(
                name: "LicenseeId",
                table: "Analytics",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "ApplicationId",
                table: "Analytics");

            migrationBuilder.DropColumn(
                name: "LicenseeId",
                table: "Analytics");
        }
    }
}
