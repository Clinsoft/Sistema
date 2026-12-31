using Sistema.Domain.Desempenho.Entities;
using Xunit;

namespace Sistema.UnitTests.Domain.Desempenho;

public class PremioDesligadoTests
{
    [Theory]
    [InlineData(false, 400)]
    [InlineData(true, 0)]
    public void Contrato_encerrado_antes_do_pagamento_zera(bool desligado, decimal esperado)
    {
        var a = ApuracaoMensalPremiacao.Criar(Guid.NewGuid(), Guid.NewGuid(), Guid.NewGuid(), 2026, 10);
        a.MarcarDesligamento(desligado);
        var r = CalculoPremiacao.Calcular(Guid.NewGuid(), "Ana", Guid.NewGuid(), 100, 100, 50, 50, 100, 4,
            ConfiguracaoPremiacao.Padrao(Guid.NewGuid()), 400, a, 2026);
        Assert.Equal(esperado, r.Premio);
        Assert.Equal(desligado, r.Motivo?.Contains("7.5") ?? false);
    }

    [Fact]
    public void Falta_na_escala_zera_mesmo_sem_apuracao_salva()
    {
        ResultadoPremio Calc(params DateTime[] faltas) => CalculoPremiacao.Calcular(Guid.NewGuid(), "Ana", Guid.NewGuid(), 110, 100, 110, 100, 100, 4,
            ConfiguracaoPremiacao.Padrao(Guid.NewGuid()), 400, null, 2027, faltas: faltas);
        Assert.Equal(400, Calc().Premio);
        var r = Calc(new DateTime(2027, 1, 15));
        Assert.Equal(0, r.Premio);
        Assert.Contains("15/01", r.Motivo);
    }

    [Theory]
    [InlineData(2026, 90, 100, 320)]   // regra antiga: loja 90% paga 80%
    [InlineData(2026, 100, 90, 360)]   // regra antiga: individual proporcional
    [InlineData(2027, 102.9, 110, 0)]
    [InlineData(2027, 110, 102.9, 0)]
    [InlineData(2027, 103, 103, 400)]
    public void Minimo_de_103_vale_a_partir_de_2027(int ano, decimal loja, decimal individual, decimal esperado)
    {
        var r = CalculoPremiacao.Calcular(Guid.NewGuid(), "Ana", Guid.NewGuid(), loja, 100, individual, 100, 100, 4,
            ConfiguracaoPremiacao.Padrao(Guid.NewGuid()), 400, null, ano);
        Assert.Equal(esperado, r.Premio);
        if (ano == 2027 && esperado == 0) { Assert.Contains("não atingi", r.Motivo); Assert.DoesNotContain("%", r.Motivo); }
    }
}
