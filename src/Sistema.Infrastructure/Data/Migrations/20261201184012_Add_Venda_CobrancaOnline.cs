using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_Venda_CobrancaOnline : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<string>(
                name: "CobrancaCopiaCola",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CobrancaMetodo",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "CobrancaStatus",
                table: "Vendas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "CobrancaTid",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "CobrancaCopiaCola",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "CobrancaMetodo",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "CobrancaStatus",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "CobrancaTid",
                table: "Vendas");
        }
    }
}
