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
        Assert.Contains("vendas de janeiro de 2027, a apuração será feita em fevereiro de 2027 e o pagamento será efetuado até 28 de março de 2027", t);
        Assert.Contains("conforme a Cláusula 1.4: 28 de março de 2027)", t);
        Assert.DoesNotContain("28º dia útil", t);
        Assert.Equal("2.1", RegulamentoPremiacao.VersaoDe(2027, 1));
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
