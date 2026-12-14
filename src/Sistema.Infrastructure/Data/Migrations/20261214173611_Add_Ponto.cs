using System;
using Microsoft.EntityFrameworkCore.Migrations;

#nullable disable

namespace Sistema.Infrastructure.Data.Migrations
{
    /// <inheritdoc />
    public partial class Add_Ponto : Migration
    {
        /// <inheritdoc />
        protected override void Up(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.CreateTable(
                name: "AjustesPonto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    Tipo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    HoraLocal = table.Column<DateTime>(type: "datetime2", nullable: true),
                    MarcacaoId = table.Column<Guid>(type: "uniqueidentifier", nullable: true),
                    Justificativa = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: false),
                    SolicitadoPor = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    SolicitanteNome = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    Status = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    RespondidoPor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    RespondidoEm = table.Column<DateTime>(type: "datetime2", nullable: true),
                    Ip = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_AjustesPonto", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "EspelhosPontoAceite",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Ano = table.Column<int>(type: "int", nullable: false),
                    Mes = table.Column<int>(type: "int", nullable: false),
                    Concordou = table.Column<bool>(type: "bit", nullable: false),
                    Comentario = table.Column<string>(type: "nvarchar(1000)", maxLength: 1000, nullable: true),
                    ConteudoHash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    ConteudoTexto = table.Column<string>(type: "nvarchar(max)", nullable: false),
                    Ip = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    UserAgent = table.Column<string>(type: "nvarchar(300)", maxLength: 300, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_EspelhosPontoAceite", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "MarcacoesPonto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalEstoqueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    TerminalId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    DataHoraUtc = table.Column<DateTime>(type: "datetime2", nullable: false),
                    Data = table.Column<DateTime>(type: "date", nullable: false),
                    Foto = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: false),
                    FotoHash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Hash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Codigo = table.Column<string>(type: "nvarchar(20)", maxLength: 20, nullable: false),
                    Ip = table.Column<string>(type: "nvarchar(60)", maxLength: 60, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_MarcacoesPonto", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "PinsPonto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    UsuarioId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    PinHash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Tentativas = table.Column<int>(type: "int", nullable: false),
                    BloqueadoAte = table.Column<DateTime>(type: "datetime2", nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_PinsPonto", x => x.Id);
                });

            migrationBuilder.CreateTable(
                name: "TerminaisPonto",
                columns: table => new
                {
                    Id = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    EmpresaId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    LocalEstoqueId = table.Column<Guid>(type: "uniqueidentifier", nullable: false),
                    Nome = table.Column<string>(type: "nvarchar(80)", maxLength: 80, nullable: false),
                    TokenHash = table.Column<string>(type: "nvarchar(100)", maxLength: 100, nullable: false),
                    Ativo = table.Column<bool>(type: "bit", nullable: false),
                    AutorizadoPor = table.Column<string>(type: "nvarchar(120)", maxLength: 120, nullable: true),
                    CriadoEm = table.Column<DateTime>(type: "datetime2", nullable: false),
                    AtualizadoEm = table.Column<DateTime>(type: "datetime2", nullable: true)
                },
                constraints: table =>
                {
                    table.PrimaryKey("PK_TerminaisPonto", x => x.Id);
                });

            migrationBuilder.CreateIndex(
                name: "IX_AjustesPonto_EmpresaId_UsuarioId_Data",
                table: "AjustesPonto",
                columns: new[] { "EmpresaId", "UsuarioId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_EspelhosPontoAceite_EmpresaId_UsuarioId_Ano_Mes",
                table: "EspelhosPontoAceite",
                columns: new[] { "EmpresaId", "UsuarioId", "Ano", "Mes" });

            migrationBuilder.CreateIndex(
                name: "IX_MarcacoesPonto_EmpresaId_UsuarioId_Data",
                table: "MarcacoesPonto",
                columns: new[] { "EmpresaId", "UsuarioId", "Data" });

            migrationBuilder.CreateIndex(
                name: "IX_PinsPonto_EmpresaId_UsuarioId",
                table: "PinsPonto",
                columns: new[] { "EmpresaId", "UsuarioId" },
                unique: true);

            migrationBuilder.CreateIndex(
                name: "IX_TerminaisPonto_TokenHash",
                table: "TerminaisPonto",
                column: "TokenHash");
        }

        /// <inheritdoc />
        protected override void Down(MigrationBuilder migrationBuilder)
        {
            migrationBuilder.DropTable(
                name: "AjustesPonto");

            migrationBuilder.DropTable(
                name: "EspelhosPontoAceite");

            migrationBuilder.DropTable(
                name: "MarcacoesPonto");

            migrationBuilder.DropTable(
                name: "PinsPonto");

            migrationBuilder.DropTable(
                name: "TerminaisPonto");
        }
    }
}
