using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_Advertencias : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "Advertencias",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    DataFato = table.Column<DateTime>(type: "date", nullable: true),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DiasSuspensao = table.Column<int>(type: "int", nullable: false),
                    Motivo = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Descricao = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: false),
                    Testemunhas = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    AplicadaPor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RecusouAssinar = table.Column<bool>(type: "bit", nullable: false),
                    ArquivoAssinado = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ArquivoNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ArquivoContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_Advertencias", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_Advertencias_EmpresaId_UsuarioId",
                table: "Advertencias",
                columns: new[] { "EmpresaId", "UsuarioId" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "Advertencias");
        }
    }
}
