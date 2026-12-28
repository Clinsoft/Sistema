using Sistema.Domain.Desempenho.Entities;
using Xunit;

namespace Sistema.UnitTests.Domain.Desempenho;

public class EquipeDoMesTests
{
    private static DateTime D(int m, int d) => new(2026, m, d, 15, 0, 0);

    [Fact]
    public void Quem_saiu_depois_conta_e_quem_entrou_depois_nao()
        => Assert.Equal(2, EquipeDoMes.Contar(2026, 11, new (DateTime?, DateTime?)[]
        {
            (D(10, 1), D(12, 18)),  // saiu em dezembro
            (D(10, 1), null),
            (D(10, 2), D(11, 10)),  // só 10 dias
            (D(12, 1), null),       // entrou em dezembro
        }));

    [Fact]
    public void Quem_ficou_mais_de_meio_mes_conta()
        => Assert.Equal(3, EquipeDoMes.Contar(2026, 11, new (DateTime?, DateTime?)[]
            { (D(1, 1), null), (D(1, 1), null), (D(11, 1), D(11, 20)) }));

    [Fact]
    public void Sem_inicio_nao_conta()
        => Assert.Equal(0, EquipeDoMes.Contar(2026, 11, new (DateTime?, DateTime?)[] { (null, null) }));
}
