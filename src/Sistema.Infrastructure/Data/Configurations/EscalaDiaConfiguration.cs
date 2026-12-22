using Microsoft.EntityFrameworkCore;
using Microsoft.EntityFrameworkCore.Metadata.Builders;
using Sistema.Domain.Equipe.Entities;

namespace Sistema.Infrastructure.Data.Configurations;

public class EscalaDiaConfiguration : IEntityTypeConfiguration<EscalaDia>
{
    public void Configure(EntityTypeBuilder<EscalaDia> b)
    {
        b.ToTable("EscalasDia");
        b.HasKey(x => x.Id);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Tipo).HasMaxLength(20).IsRequired();
        b.Property(x => x.Horario).HasMaxLength(80);
        b.Property(x => x.Observacao).HasMaxLength(120);
        b.Property(x => x.AtestadoArquivo).HasMaxLength(100);
        b.Property(x => x.AtestadoNome).HasMaxLength(200);
        b.Property(x => x.AtestadoContentType).HasMaxLength(100);
        b.HasIndex(x => x.AtestadoPrazo).HasFilter("[AtestadoPrazo] IS NOT NULL");
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Data }).IsUnique();
        b.HasIndex(x => new { x.EmpresaId, x.LocalEstoqueId, x.Data });
        b.Ignore(x => x.DomainEvents);
    }
}

public class EscalaTarefaSemanaConfiguration : IEntityTypeConfiguration<EscalaTarefaSemana>
{
    public void Configure(EntityTypeBuilder<EscalaTarefaSemana> b)
    {
        b.ToTable("EscalasTarefaSemana");
        b.HasKey(x => x.Id);
        b.Property(x => x.InicioSemana).HasColumnType("date");
        b.Property(x => x.Tarefa).HasMaxLength(40).IsRequired();
        b.HasIndex(x => new { x.EmpresaId, x.LocalEstoqueId, x.InicioSemana, x.Tarefa }).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }
}

public class ChecklistDiaConfiguration : IEntityTypeConfiguration<ChecklistDia>
{
    public void Configure(EntityTypeBuilder<ChecklistDia> b)
    {
        b.ToTable("ChecklistsDia");
        b.HasKey(x => x.Id);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Tarefa).HasMaxLength(40).IsRequired();
        b.Property(x => x.Itens).HasColumnType("nvarchar(max)").IsRequired();
        b.HasIndex(x => new { x.EmpresaId, x.LocalEstoqueId, x.Data, x.Tarefa }).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }
}

public class EscalaAceiteConfiguration : IEntityTypeConfiguration<EscalaAceite>
{
    public void Configure(EntityTypeBuilder<EscalaAceite> b)
    {
        b.ToTable("EscalaAceites");
        b.HasKey(x => x.Id);
        b.Property(x => x.Hash).HasMaxLength(64).IsRequired();
        b.Property(x => x.Resumo).HasColumnType("nvarchar(max)").IsRequired();
        b.Property(x => x.Ip).HasMaxLength(64);
        b.Property(x => x.UserAgent).HasMaxLength(300);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Ano, x.Mes });
        b.Ignore(x => x.DomainEvents);
    }
}

public class AdmissaoProcessoConfiguration : IEntityTypeConfiguration<AdmissaoProcesso>
{
    public void Configure(EntityTypeBuilder<AdmissaoProcesso> b)
    {
        b.ToTable("AdmissoesProcesso");
        b.HasKey(x => x.Id);
        b.Property(x => x.Codigo).HasMaxLength(12).IsRequired();
        b.Property(x => x.Token).HasMaxLength(64).IsRequired();
        b.Property(x => x.Cpf).HasMaxLength(14).IsRequired();
        b.Property(x => x.Nome).HasMaxLength(150).IsRequired();
        b.Property(x => x.Celular).HasMaxLength(20).IsRequired();
        b.Property(x => x.Email).HasMaxLength(150);
        b.Property(x => x.Cargo).HasMaxLength(80).IsRequired();
        b.Property(x => x.Salario).HasPrecision(18, 2);
        b.Property(x => x.DataAdmissao).HasColumnType("date");
        b.Property(x => x.DataLimite).HasColumnType("date");
        b.Property(x => x.PeriodoExperiencia).HasMaxLength(20);
        b.Property(x => x.Etapa).HasMaxLength(30).IsRequired();
        b.Property(x => x.AguardandoQuem).HasMaxLength(20).IsRequired();
        b.Property(x => x.DadosJson).HasColumnType("nvarchar(max)");
        b.Property(x => x.ExameLocal).HasMaxLength(200);
        b.Property(x => x.TermosHash).HasMaxLength(64);
        b.Property(x => x.TermosIp).HasMaxLength(64);
        b.Property(x => x.TermosUserAgent).HasMaxLength(300);
        b.Property(x => x.OpcaoValeTransporte).HasMaxLength(300);
        b.Property(x => x.TermosTexto).HasColumnType("nvarchar(max)");
        b.Property(x => x.Representante).HasMaxLength(200);
        b.Property(x => x.PoliticasEntregues).HasMaxLength(2000);
        b.Property(x => x.FinalizadoPor).HasMaxLength(100);
        b.Property(x => x.CanceladoPor).HasMaxLength(30);
        b.Property(x => x.Motivo).HasMaxLength(500);
        b.HasIndex(x => x.Token).IsUnique();
        b.HasIndex(x => new { x.EmpresaId, x.Etapa });
        b.Ignore(x => x.DomainEvents);
    }
}

public class AdmissaoDocumentoConfiguration : IEntityTypeConfiguration<AdmissaoDocumento>
{
    public void Configure(EntityTypeBuilder<AdmissaoDocumento> b)
    {
        b.ToTable("AdmissoesDocumento");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(60).IsRequired();
        b.Property(x => x.NomeOriginal).HasMaxLength(200).IsRequired();
        b.Property(x => x.Arquivo).HasMaxLength(100).IsRequired();
        b.Property(x => x.ContentType).HasMaxLength(100).IsRequired();
        b.Property(x => x.EnviadoPor).HasMaxLength(20).IsRequired();
        b.HasIndex(x => x.ProcessoId);
        b.Ignore(x => x.DomainEvents);
    }
}

public class FeriasColaboradorConfiguration : IEntityTypeConfiguration<FeriasColaborador>
{
    public void Configure(EntityTypeBuilder<FeriasColaborador> b)
    {
        b.ToTable("FeriasColaborador");
        b.HasKey(x => x.Id);
        b.Property(x => x.AquisitivoInicio).HasColumnType("date");
        b.Property(x => x.Inicio).HasColumnType("date");
        b.Property(x => x.Observacao).HasMaxLength(200);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId });
        b.Ignore(x => x.DomainEvents);
    }
}

public class AdvertenciaConfiguration : IEntityTypeConfiguration<Advertencia>
{
    public void Configure(EntityTypeBuilder<Advertencia> b)
    {
        b.ToTable("Advertencias");
        b.HasKey(x => x.Id);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.DataFato).HasColumnType("date");
        b.Property(x => x.Tipo).HasMaxLength(20);
        b.Property(x => x.Motivo).HasMaxLength(80);
        b.Property(x => x.Descricao).HasMaxLength(2000);
        b.Property(x => x.Testemunhas).HasMaxLength(300);
        b.Property(x => x.AplicadaPor).HasMaxLength(120);
        b.Property(x => x.ArquivoAssinado).HasMaxLength(100);
        b.Property(x => x.ArquivoNome).HasMaxLength(200);
        b.Property(x => x.ArquivoContentType).HasMaxLength(100);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId });
        b.Ignore(x => x.DomainEvents);
    }
}

public class RegistroRhConfiguration : IEntityTypeConfiguration<RegistroRh>
{
    public void Configure(EntityTypeBuilder<RegistroRh> b)
    {
        b.ToTable("RegistrosRh");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(20);
        b.Property(x => x.Subtipo).HasMaxLength(100);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Validade).HasColumnType("date");
        b.Property(x => x.Descricao).HasMaxLength(1000);
        b.Property(x => x.Arquivo).HasMaxLength(100);
        b.Property(x => x.ArquivoNome).HasMaxLength(200);
        b.Property(x => x.ArquivoContentType).HasMaxLength(100);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Tipo });
        b.Ignore(x => x.DomainEvents);
    }
}

public class FichaColaboradorConfiguration : IEntityTypeConfiguration<FichaColaborador>
{
    public void Configure(EntityTypeBuilder<FichaColaborador> b)
    {
        b.ToTable("FichasColaborador");
        b.HasKey(x => x.Id);
        b.Property(x => x.Rg).HasMaxLength(20);
        b.Property(x => x.DataNascimento).HasColumnType("date");
        b.Property(x => x.ValeTransporteDia).HasPrecision(10, 2);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }
}

public class DocumentoEmpresaConfiguration : IEntityTypeConfiguration<DocumentoEmpresa>
{
    public void Configure(EntityTypeBuilder<DocumentoEmpresa> b)
    {
        b.ToTable("DocumentosEmpresa");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(20);
        b.Property(x => x.Titulo).HasMaxLength(150);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Validade).HasColumnType("date");
        b.Property(x => x.Responsavel).HasMaxLength(150);
        b.Property(x => x.Arquivo).HasMaxLength(100);
        b.Property(x => x.ArquivoNome).HasMaxLength(200);
        b.Property(x => x.ArquivoContentType).HasMaxLength(100);
        b.HasIndex(x => new { x.EmpresaId, x.Tipo });
        b.Ignore(x => x.DomainEvents);
    }
}

public class FormularioRhConfiguration : IEntityTypeConfiguration<FormularioRh>
{
    public void Configure(EntityTypeBuilder<FormularioRh> b)
    {
        b.ToTable("FormulariosRh");
        b.HasKey(x => x.Id);
        b.Property(x => x.Tipo).HasMaxLength(20);
        b.Property(x => x.Referencia).HasMaxLength(20);
        b.Property(x => x.Media).HasPrecision(4, 2);
        b.Property(x => x.Decisao).HasMaxLength(80);
        b.Property(x => x.Comentario).HasMaxLength(2000);
        b.Property(x => x.PreenchidoPor).HasMaxLength(120);
        b.Property(x => x.Data).HasColumnType("date");
        b.HasIndex(x => new { x.EmpresaId, x.Tipo });
        b.Ignore(x => x.DomainEvents);
    }
}

public class PesquisaClimaConfiguration : IEntityTypeConfiguration<PesquisaClima>
{
    public void Configure(EntityTypeBuilder<PesquisaClima> b)
    {
        b.ToTable("PesquisasClima");
        b.HasKey(x => x.Id);
        b.Property(x => x.Titulo).HasMaxLength(120);
        b.Property(x => x.Inicio).HasColumnType("date");
        b.Property(x => x.Fim).HasColumnType("date");
        b.Ignore(x => x.DomainEvents);
    }
}

public class ClimaParticipacaoConfiguration : IEntityTypeConfiguration<ClimaParticipacao>
{
    public void Configure(EntityTypeBuilder<ClimaParticipacao> b)
    {
        b.ToTable("ClimaParticipacoes");
        b.HasKey(x => x.Id);
        b.HasIndex(x => new { x.PesquisaId, x.UsuarioId }).IsUnique();
        b.Ignore(x => x.DomainEvents);
    }
}

public class TerminalPontoConfiguration : IEntityTypeConfiguration<TerminalPonto>
{
    public void Configure(EntityTypeBuilder<TerminalPonto> b)
    {
        b.ToTable("TerminaisPonto"); b.HasKey(x => x.Id);
        b.Property(x => x.Nome).HasMaxLength(80); b.Property(x => x.TokenHash).HasMaxLength(100); b.Property(x => x.AutorizadoPor).HasMaxLength(120);
        b.HasIndex(x => x.TokenHash); b.Ignore(x => x.DomainEvents);
    }
}

public class MarcacaoPontoConfiguration : IEntityTypeConfiguration<MarcacaoPonto>
{
    public void Configure(EntityTypeBuilder<MarcacaoPonto> b)
    {
        b.ToTable("MarcacoesPonto"); b.HasKey(x => x.Id);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Foto).HasMaxLength(120); b.Property(x => x.FotoHash).HasMaxLength(100);
        b.Property(x => x.Hash).HasMaxLength(100); b.Property(x => x.Codigo).HasMaxLength(20); b.Property(x => x.Ip).HasMaxLength(60);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Data }); b.Ignore(x => x.DomainEvents);
    }
}

public class AjustePontoConfiguration : IEntityTypeConfiguration<AjustePonto>
{
    public void Configure(EntityTypeBuilder<AjustePonto> b)
    {
        b.ToTable("AjustesPonto"); b.HasKey(x => x.Id);
        b.Property(x => x.Data).HasColumnType("date");
        b.Property(x => x.Tipo).HasMaxLength(20); b.Property(x => x.Justificativa).HasMaxLength(300);
        b.Property(x => x.SolicitadoPor).HasMaxLength(20); b.Property(x => x.SolicitanteNome).HasMaxLength(120);
        b.Property(x => x.Status).HasMaxLength(20); b.Property(x => x.RespondidoPor).HasMaxLength(120); b.Property(x => x.Ip).HasMaxLength(60);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Data }); b.Ignore(x => x.DomainEvents);
    }
}

public class EspelhoPontoAceiteConfiguration : IEntityTypeConfiguration<EspelhoPontoAceite>
{
    public void Configure(EntityTypeBuilder<EspelhoPontoAceite> b)
    {
        b.ToTable("EspelhosPontoAceite"); b.HasKey(x => x.Id);
        b.Property(x => x.Comentario).HasMaxLength(1000); b.Property(x => x.ConteudoHash).HasMaxLength(100);
        b.Property(x => x.Ip).HasMaxLength(60); b.Property(x => x.UserAgent).HasMaxLength(300);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Ano, x.Mes }); b.Ignore(x => x.DomainEvents);
    }
}

public class PinPontoConfiguration : IEntityTypeConfiguration<PinPonto>
{
    public void Configure(EntityTypeBuilder<PinPonto> b)
    {
        b.ToTable("PinsPonto"); b.HasKey(x => x.Id);
        b.Property(x => x.PinHash).HasMaxLength(100);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique(); b.Ignore(x => x.DomainEvents);
    }
}

public class FeriadoConfiguration : IEntityTypeConfiguration<Feriado>
{
    public void Configure(EntityTypeBuilder<Feriado> b)
    {
        b.ToTable("Feriados"); b.HasKey(x => x.Id); b.Property(x => x.Data).HasColumnType("date"); b.Property(x => x.Nome).HasMaxLength(120);
        b.HasIndex(x => new { x.EmpresaId, x.Data }); b.Ignore(x => x.DomainEvents);
    }
}
public class FeriadoTrabalhadoConfiguration : IEntityTypeConfiguration<FeriadoTrabalhado>
{
    public void Configure(EntityTypeBuilder<FeriadoTrabalhado> b)
    {
        b.ToTable("FeriadosTrabalhados"); b.HasKey(x => x.Id); b.Property(x => x.Data).HasColumnType("date"); b.Property(x => x.FolgaEm).HasColumnType("date");
        b.Property(x => x.Compensacao).HasMaxLength(10); b.Property(x => x.Observacao).HasMaxLength(300); b.Property(x => x.DefinidoPor).HasMaxLength(120);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Data }).IsUnique(); b.Ignore(x => x.DomainEvents);
    }
}
public class HoleriteConfiguration : IEntityTypeConfiguration<Holerite>
{
    public void Configure(EntityTypeBuilder<Holerite> b)
    {
        b.ToTable("Holerites"); b.HasKey(x => x.Id); b.Property(x => x.Tipo).HasMaxLength(30);
        b.Property(x => x.Arquivo).HasMaxLength(120); b.Property(x => x.ArquivoNome).HasMaxLength(200); b.Property(x => x.ArquivoHash).HasMaxLength(100);
        b.Property(x => x.CienteIp).HasMaxLength(60); b.HasIndex(x => new { x.EmpresaId, x.UsuarioId, x.Ano, x.Mes }); b.Ignore(x => x.DomainEvents);
    }
}
public class ComunicadoConfiguration : IEntityTypeConfiguration<Comunicado>
{
    public void Configure(EntityTypeBuilder<Comunicado> b)
    {
        b.ToTable("Comunicados"); b.HasKey(x => x.Id); b.Property(x => x.Titulo).HasMaxLength(150); b.Property(x => x.CriadoPor).HasMaxLength(120);
        b.HasIndex(x => x.EmpresaId); b.Ignore(x => x.DomainEvents);
    }
}
public class ComunicadoCienciaConfiguration : IEntityTypeConfiguration<ComunicadoCiencia>
{
    public void Configure(EntityTypeBuilder<ComunicadoCiencia> b)
    {
        b.ToTable("ComunicadosCiencia"); b.HasKey(x => x.Id); b.Property(x => x.TextoHash).HasMaxLength(100); b.Property(x => x.Ip).HasMaxLength(60);
        b.HasIndex(x => new { x.ComunicadoId, x.UsuarioId }).IsUnique(); b.Ignore(x => x.DomainEvents);
    }
}
public class PedidoFeriasConfiguration : IEntityTypeConfiguration<PedidoFerias>
{
    public void Configure(EntityTypeBuilder<PedidoFerias> b)
    {
        b.ToTable("PedidosFerias"); b.HasKey(x => x.Id); b.Property(x => x.Inicio).HasColumnType("date");
        b.Property(x => x.Observacao).HasMaxLength(500); b.Property(x => x.Status).HasMaxLength(20);
        b.Property(x => x.RespondidoPor).HasMaxLength(120); b.Property(x => x.Resposta).HasMaxLength(500);
        b.HasIndex(x => new { x.EmpresaId, x.Status }); b.Ignore(x => x.DomainEvents);
    }
}
public class ChecklistDesligamentoConfiguration : IEntityTypeConfiguration<ChecklistDesligamento>
{
    public void Configure(EntityTypeBuilder<ChecklistDesligamento> b)
    {
        b.ToTable("ChecklistsDesligamento"); b.HasKey(x => x.Id); b.Property(x => x.DataSaida).HasColumnType("date"); b.Property(x => x.Motivo).HasMaxLength(40);
        b.Property(x => x.DataComunicacao).HasColumnType("date"); b.Property(x => x.Aviso).HasMaxLength(20); b.Property(x => x.ExameToken).HasMaxLength(64);
        b.Property(x => x.Arquivo).HasMaxLength(80); b.Property(x => x.ArquivoNome).HasMaxLength(200);
        b.HasIndex(x => new { x.EmpresaId, x.UsuarioId }).IsUnique(); b.Ignore(x => x.DomainEvents);
    }
}
public class AcidenteTrabalhoConfiguration : IEntityTypeConfiguration<AcidenteTrabalho>
{
    public void Configure(EntityTypeBuilder<AcidenteTrabalho> b)
    {
        b.ToTable("AcidentesTrabalho"); b.HasKey(x => x.Id); b.Property(x => x.Tipo).HasMaxLength(20); b.Property(x => x.Local).HasMaxLength(200);
        b.Property(x => x.ParteCorpo).HasMaxLength(120); b.Property(x => x.Testemunhas).HasMaxLength(400); b.Property(x => x.CatNumero).HasMaxLength(40);
        b.Property(x => x.Arquivo).HasMaxLength(120); b.Property(x => x.ArquivoNome).HasMaxLength(200);
        b.HasIndex(x => x.EmpresaId); b.Ignore(x => x.DomainEvents);
    }
}
