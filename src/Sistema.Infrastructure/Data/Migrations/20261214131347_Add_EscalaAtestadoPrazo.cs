using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_EscalaAtestadoPrazo : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<DateTime>(
                name: "AtestadoPrazo",
                table: "EscalasDia",
                type: "datetime2",
                nullable: true);

            migrationBuilder.CreateIndex(
                name: "IX_EscalasDia_AtestadoPrazo",
                table: "EscalasDia",
                column: "AtestadoPrazo",
                filter: "[AtestadoPrazo] IS NOT NULL");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropIndex(
                name: "IX_EscalasDia_AtestadoPrazo",
                table: "EscalasDia");

            migrationBuilder.DropColumn(
                name: "AtestadoPrazo",
                table: "EscalasDia");
        }
    }
}
