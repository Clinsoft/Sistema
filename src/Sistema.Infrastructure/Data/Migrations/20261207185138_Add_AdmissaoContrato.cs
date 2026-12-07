using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_AdmissaoContrato : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "BancoHoras",
                table: "AdmissoesProcesso",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "PoliticasEntregues",
                table: "AdmissoesProcesso",
                type: "nvarchar(2000)",
                maxLength: 2000,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "Representante",
                table: "AdmissoesProcesso",
                type: "nvarchar(200)",
                maxLength: 200,
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "TermosTexto",
                table: "AdmissoesProcesso",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "BancoHoras",
                table: "AdmissoesProcesso");

            migrationBuilder.DropColumn(
                name: "PoliticasEntregues",
                table: "AdmissoesProcesso");

            migrationBuilder.DropColumn(
                name: "Representante",
                table: "AdmissoesProcesso");

            migrationBuilder.DropColumn(
                name: "TermosTexto",
                table: "AdmissoesProcesso");
        }
    }
}
