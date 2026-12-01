using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_Venda_Entrega : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.AddColumn<bool>(
                name: "EhEntrega",
                table: "Vendas",
                type: "bit",
                nullable: false,
                defaultValue: false);

            migrationBuilder.AddColumn<string>(
                name: "EntregaEndereco",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntregaNome",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<int>(
                name: "EntregaStatus",
                table: "Vendas",
                type: "int",
                nullable: true);

            migrationBuilder.AddColumn<string>(
                name: "EntregaTelefone",
                table: "Vendas",
                type: "nvarchar(max)",
                nullable: true);

            migrationBuilder.AddColumn<decimal>(
                name: "TaxaEntrega",
                table: "Vendas",
                type: "decimal(18,2)",
                nullable: false,
                defaultValue: 0m);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropColumn(
                name: "EhEntrega",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "EntregaEndereco",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "EntregaNome",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "EntregaStatus",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "EntregaTelefone",
                table: "Vendas");

            migrationBuilder.DropColumn(
                name: "TaxaEntrega",
                table: "Vendas");
        }
    }
}
