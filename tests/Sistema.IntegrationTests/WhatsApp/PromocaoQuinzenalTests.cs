using Sistema.Infrastructure.Jobs;
using Xunit;

namespace Sistema.IntegrationTests.WhatsApp;

public class PromocaoQuinzenalTests
{
    [Theory]
    [InlineData("2026-12-17", false)]  // antes do início
    [InlineData("2026-12-23", false)]
    [InlineData("2026-12-24", true)]
    [InlineData("2026-12-31", false)]  // quinta do meio: não envia
    [InlineData("2027-01-07", true)]
    [InlineData("2027-01-14", false)]
    [InlineData("2027-01-21", true)]
    public void Promocao_sai_de_15_em_15_dias(string dia, bool esperado)
        => Assert.Equal(esperado, WhatsAppDisparoJob.EhDiaDePromocao(DateTime.Parse(dia)));
}
