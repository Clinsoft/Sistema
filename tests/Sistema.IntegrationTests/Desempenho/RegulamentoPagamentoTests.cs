using Sistema.Infrastructure.Desempenho;
using Xunit;

namespace Sistema.IntegrationTests.Desempenho;

public class RegulamentoPagamentoTests
{
    private static string Texto(int ano, int mes) =>
        RegulamentoPremiacao.Gerar("EcoGranel", "Loja", ano, mes, 1000, 500, 400, 320, 95, 90, 90, 80);

    [Fact]
    public void De_janeiro_2027_em_diante_paga_no_dia_28()
    {
        var t = Texto(2027, 1);
        Assert.Contains("vendas de janeiro de 2027, a apuração será feita em fevereiro de 2027 e o pagamento será efetuado em 29 de março de 2027", t);
        // Só o valor a vender (1000 e 500 já com o adicional), sem falar em percentual.
        Assert.Contains("A Meta da Loja no mês é de R$ 1.030,00.", t);
        Assert.Contains("A Meta Individual no mês é de R$ 515,00.", t);
        Assert.DoesNotContain("103%", t);
        Assert.Contains("tiver sido dispensado, com ou sem justa causa", t);
        Assert.DoesNotContain("90%", t);
        Assert.DoesNotContain("{", t);
        Assert.Contains("efetuado no dia 28 do mês subsequente à apuração. Se o dia 28 cair em final de semana", t);
        Assert.DoesNotContain("28º dia útil", t);
        Assert.Contains("efetuado em 28 de abril de 2027", Texto(2027, 2));    // quarta
        Assert.Contains("efetuado em 30 de agosto de 2027", Texto(2027, 6));   // 28 é sábado
        Assert.Equal("3.0", RegulamentoPremiacao.VersaoDe(2027, 1));
    }

    [Fact]
    public void Dezembro_2026_mantem_o_texto_aceito()
    {
        var t = Texto(2026, 12);
        Assert.Contains("será efetuado até o 28º dia útil do mês subsequente ao da apuração.", t);
        Assert.Contains("na data do pagamento (28º dia útil do mês subsequente à apuração), sendo", t);
        Assert.Equal("2.0", RegulamentoPremiacao.VersaoDe(2026, 12));
    }
}
