using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace TNT.Services.Service.Migrations
{
    /// <inheritdoc />
    public partial class AddLicenseRegisteredOn : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTimeOffset>(
                name: "RegisteredOn",
                table: "Licensee",
                type: "TEXT",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "RegisteredOn",
                table: "Licensee");
        }
    }
}
