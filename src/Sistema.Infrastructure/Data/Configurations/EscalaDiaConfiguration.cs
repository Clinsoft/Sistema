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
