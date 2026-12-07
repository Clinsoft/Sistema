using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_Admissoes : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AdmissoesDocumento",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    ProcessoId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: false),
                    NomeOriginal = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: false),
                    Arquivo = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ContentType = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tamanho = table.Column<long>(type: "bigint", nullable: false),
                    EnviadoPor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissoesDocumento", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "AdmissoesProcesso",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalEstoqueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(12)", maxLength: 12, nullable: false),
                    Token = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: false),
                    Cpf = table.Column<string>(type: "nvarchar(14)", maxLength: 14, nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: false),
                    Celular = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Email = table.Column<string>(type: "nvarchar(150)", maxLength: 150, nullable: true),
                    Cargo = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    Salario = table.Column<decimal>(type: "decimal(18,2)", precision: 18, scale: 2, nullable: false),
                    DataAdmissao = table.Column<DateTime>(type: "date", nullable: false),
                    DataLimite = table.Column<DateTime>(type: "date", nullable: false),
                    PeriodoExperiencia = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: true),
                    Comissionado = table.Column<bool>(type: "bit", nullable: false),
                    Etapa = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: false),
                    AguardandoQuem = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    DadosJson = table.Column<string>(type: "nvarchar(max)", nullable: true),
                    DadosEnviadosEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExameData = table.Column<DateTime>(type: "datetime2", nullable: true),
                    ExameLocal = table.Column<string>(type: "nvarchar(200)", maxLength: 200, nullable: true),
                    ExameApto = table.Column<bool>(type: "bit", nullable: true),
                    TermosAceitosEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    TermosHash = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    TermosIp = table.Column<string>(type: "nvarchar(64)", maxLength: 64, nullable: true),
                    TermosUserAgent = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    OpcaoValeTransporte = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    FinalizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    FinalizadoPor = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: true),
                    CanceladoPor = table.Column<string>(type: "nvarchar(30)", maxLength: 30, nullable: true),
                    Motivo = table.Column<string>(type: "nvarchar(500)", maxLength: 500, nullable: true),
                    ConviteEnviadoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AdmissoesProcesso", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissoesDocumento_ProcessoId",
                table: "AdmissoesDocumento",
                column: "ProcessoId");

            migrationBuilder.CreateIndex(
                name: "IX_AdmissoesProcesso_EmpresaId_Etapa",
                table: "AdmissoesProcesso",
                columns: new[] { "EmpresaId", "Etapa" });

            migrationBuilder.CreateIndex(
                name: "IX_AdmissoesProcesso_Token",
                table: "AdmissoesProcesso",
                column: "Token",
                unique: true);
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AdmissoesDocumento");

            migrationBuilder.DropTable(
                name: "AdmissoesProcesso");
        }
    }
}
