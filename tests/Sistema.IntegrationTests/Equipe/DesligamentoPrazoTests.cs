using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Equipe;
using Xunit;

namespace Sistema.IntegrationTests.Equipe;

public class DesligamentoPrazoTests
{
    private static readonly HashSet<DateTime> Feriados = [new(2026, 11, 20), new(2027, 4, 21)];

    [Theory]
    [InlineData("2026-12-18", "2026-12-28")]  // segunda: fica
    [InlineData("2026-12-19", "2026-12-29")]
    [InlineData("2026-12-16", "2026-12-24")]  // cai sábado 26 → sexta 25 é Natal → quinta 24
    [InlineData("2026-12-22", "2026-12-31")]  // cai em 01/01 → 31/12
    [InlineData("2026-12-09", "2026-12-18")]  // cai sábado 19 → sexta 18
    [InlineData("2026-12-10", "2026-12-18")]  // cai domingo 20 → sexta 18
    [InlineData("2026-11-10", "2026-11-19")]  // cai no feriado 20/11 → quinta 19
    public void Prazo_antecipa_para_dia_util(string inicio, string esperado)
        => Assert.Equal(DateTime.Parse(esperado), DesligamentoService.Prazo(DateTime.Parse(inicio), Feriados));

    [Theory]
    [InlineData("NaoCumprido", "2026-12-18")]
    [InlineData("Indenizado", "2026-12-18")]
    [InlineData("Trabalhado", "2027-01-17")]
    public void Conta_do_pedido_exceto_no_aviso_trabalhado(string aviso, string esperado)
        => Assert.Equal(DateTime.Parse(esperado), DesligamentoService.InicioPrazo(new ChecklistDesligamento
            { DataComunicacao = new(2026, 12, 18), DataSaida = new(2027, 1, 17), Aviso = aviso }));
}
