using Sistema.Domain.Marketing.Entities;
using Xunit;

namespace Sistema.UnitTests.Domain.Marketing;

public class SorteioNumerosTests
{
    private static Promocao Sorteio(bool cumulativo, string tipo = "Sorteio") => Promocao.Criar(
        Guid.NewGuid(), "Vale-compras", tipo, "Percentual", 0, new DateTime(2026, 12, 22), new DateTime(2027, 1, 29),
        "Todos", null, 0, 0, 80m, 0, false, cumulativo);

    [Theory]
    [InlineData(79.99, 0)]
    [InlineData(80, 1)]
    [InlineData(159.99, 1)]
    [InlineData(160, 2)]
    [InlineData(201.67, 2)]
    public void Um_numero_a_cada_multiplo_do_valor(decimal total, int esperado)
        => Assert.Equal(esperado, Sorteio(true).NumerosDaSorte(total));

    [Fact]
    public void Sem_multiplo_e_um_numero_por_compra()
        => Assert.Equal(1, Sorteio(false).NumerosDaSorte(500m));

    [Fact]
    public void Outro_tipo_de_promocao_nao_da_numero()
        => Assert.Equal(0, Sorteio(true, "Desconto").NumerosDaSorte(500m));
}
