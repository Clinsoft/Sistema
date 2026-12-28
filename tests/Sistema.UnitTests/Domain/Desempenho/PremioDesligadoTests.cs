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
            ConfiguracaoPremiacao.Padrao(Guid.NewGuid()), 400, a);
        Assert.Equal(esperado, r.Premio);
        Assert.Equal(desligado, r.Motivo?.Contains("7.5") ?? false);
    }
}
