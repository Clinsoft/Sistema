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
