using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_FormulariosRh : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "ClimaParticipacoes",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PesquisaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_ClimaParticipacoes", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "DocumentosEmpresa",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    Validade = table.Column<DateTime>(type: "date", nullable: true),
                    Responsavel = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Texto = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    Arquivo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    ArquivoNome = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ArquivoContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_DocumentosEmpresa", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "FormulariosRh",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    PesquisaId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    LocalEstoqueId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Referencia = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    RespostasJson = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Media = table.Column<decimal>(type: "decimal(4,2)", precision: 4, scale: 2, nullable: true),
                    Decisao = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: true),
                    Comentario = table.Column<string>(type: "nvarchar(2000)", maxLength: 2000, nullable: true),
                    PreenchidoPor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_FormulariosRh", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PesquisasClima",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Titulo = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    Inicio = table.Column<DateTime>(type: "date", nullable: false),
                    Fim = table.Column<DateTime>(type: "date", nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PesquisasClima", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_ClimaParticipacoes_PesquisaId_UsuarioId",
                table: "ClimaParticipacoes",
                columns: new[] { "PesquisaId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_DocumentosEmpresa_EmpresaId_Tipo",
                table: "DocumentosEmpresa",
                columns: new[] { "EmpresaId", "Tipo" });

            migrationBuilder.CreateIndex(
                name: "IX_FormulariosRh_EmpresaId_Tipo",
                table: "FormulariosRh",
                columns: new[] { "EmpresaId", "Tipo" });
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "ClimaParticipacoes");

            migrationBuilder.DropTable(
                name: "DocumentosEmpresa");

            migrationBuilder.DropTable(
                name: "FormulariosRh");

            migrationBuilder.DropTable(
                name: "PesquisasClima");
        }
    }
}
