using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_EscalaAtestado : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "AtestadoArquivo",
                table: "EscalasDia",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AtestadoContentType",
                table: "EscalasDia",
                type: "nvarchar(100)",
                maxLength: 100,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "AtestadoNome",
                table: "EscalasDia",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "AtestadoArquivo",
                table: "EscalasDia");

            migrationBuilder.DropColumn(
                name: "AtestadoContentType",
                table: "EscalasDia");

            migrationBuilder.DropColumn(
                name: "AtestadoNome",
                table: "EscalasDia");
        }
    }
}
