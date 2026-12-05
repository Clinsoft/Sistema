using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_EscalasDia : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "EscalasDia",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalEstoqueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Horario = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Observacao = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EscalasDia", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_EscalasDia_EmpresaId_LocalEstoqueId_Data",
                table: "EscalasDia",
                columns: new[] { "EmpresaId", "LocalEstoqueId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_EscalasDia_EmpresaId_UsuarioId_Data",
                table: "EscalasDia",
                columns: new[] { "EmpresaId", "UsuarioId", "Data" },
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "EscalasDia");
        }
    }
}
