using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging.Abstractions;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Desempenho.Entities;
using Sistema.Domain.Estoque.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Desempenho;
using Sistema.Infrastructure.Jobs;
using Sistema.IntegrationTests.Infrastructure;

namespace Sistema.IntegrationTests.Desempenho;

public class PremioContaPagarTests
{
    [Theory]
    [InlineData(2026, 10, "2026-12-28")]
    [InlineData(2026, 11, "2027-01-28")]
    [InlineData(2026, 12, "2027-03-01")]   // 28/02/2027 é domingo
    public void Vencimento_segue_o_regulamento(int ano, int mes, string esperado)
        => Assert.Equal(DateTime.Parse(esperado), CalculoPremiacao.DataPagamento(ano, mes));

    [Fact]
    public void Documento_identifica_o_mes() => Assert.Equal("PREMIO 2026-10", ArquivarDemonstrativosJob.DocumentoPremio(2026, 10));

    [Fact]
    public async Task Conta_acompanha_a_apuracao_sem_duplicar_nem_mexer_na_paga()
    {
        QuestPDF.Settings.License = QuestPDF.Infrastructure.LicenseType.Community;
        var db = TestServiceProvider.Criar().GetRequiredService<SistemaDbContext>();
        void Def(object o, string prop, object v) => o.GetType().GetProperty(prop)!.SetValue(o, v);
        var emp = (Empresa)Activator.CreateInstance(typeof(Empresa), true)!;
        foreach (var pr in typeof(Empresa).GetProperties().Where(x => x.PropertyType == typeof(string) && x.SetMethod != null)) pr.SetValue(emp, "X");
        db.Empresas.Add(emp);
        var loja = LocalEstoque.Criar(emp.Id, "Loja");
        db.LocaisEstoque.Add(loja);
        var u = Usuario.CriarColaborador(emp.Id, "Fulana");
        u.DefinirUnidade(loja.Id);
        db.Usuarios.Add(u);
        var ini = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
        var (ano, mes) = (ini.Year, ini.Month);
        db.MetasPremiacaoLoja.Add(MetaPremiacaoLoja.Criar(emp.Id, loja.Id, ano, mes, 1000, 1000));
        var v = Venda.Iniciar(emp.Id, u.Id, loja.Id, "1", null, u.Id);
        Def(v, "Total", 1100m); Def(v, "Status", StatusVenda.Finalizada); Def(v, "DataHora", ini.AddDays(3));
        db.Vendas.Add(v);
        var seg = ini; while (seg.DayOfWeek != DayOfWeek.Monday) seg = seg.AddDays(1);
        var av = AvaliacaoDesempenhoSemanal.Criar(emp.Id, loja.Id, u.Id, seg);
        void Nota(NivelItem n) => av.Definir(n, n, n, n, n, n, n, n, n, n, n, null);
        Nota(NivelItem.Consistente);
        db.AvaliacoesDesempenho.Add(av);
        await db.SaveChangesAsync();

        var job = new ArquivarDemonstrativosJob(db, new PremiacaoCalculoService(db, new MetaEfetivaService(db)),
            NullLogger<ArquivarDemonstrativosJob>.Instance);
        Task<List<LancamentoFinanceiro>> Contas() => db.LancamentosFinanceiros.OrderBy(l => l.CriadoEm).ToListAsync();

        // Sem elegibilidade salva, a apuração não está concluída
        Assert.Equal(0, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        Assert.Empty(await Contas());

        var ap = ApuracaoMensalPremiacao.Criar(emp.Id, loja.Id, u.Id, ano, mes);
        db.ApuracoesPremiacao.Add(ap);
        await db.SaveChangesAsync();
        Assert.Equal(1, (await job.ArquivarAsync(emp.Id, ano, mes, u.Id)).Contas);
        var c = Assert.Single(await Contas());
        var cheio = c.ValorOriginal;
        Assert.True(cheio > 0);
        Assert.Equal(CalculoPremiacao.DataPagamento(ano, mes), c.DataVencimento);
        Assert.Equal((loja.Id, u.Id, "Pessoas"), (c.LocalEstoqueId, c.ColaboradorId, c.Categoria));
        Assert.Equal(cheio, (await db.DemonstrativosArquivados.SingleAsync()).Premio);

        // Repetir não duplica; nota menor atualiza o valor
        Assert.Equal(0, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        Nota(NivelItem.Parcial); await db.SaveChangesAsync();
        Assert.Equal(1, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        Assert.True(Assert.Single(await Contas()).ValorOriginal < cheio);

        // Desligamento cancela; desfazer recria
        ap.MarcarDesligamento(true); await db.SaveChangesAsync();
        await job.ArquivarAsync(emp.Id, ano, mes);
        Assert.Equal(StatusLancamento.Cancelado, Assert.Single(await Contas()).Status);
        ap.MarcarDesligamento(false); await db.SaveChangesAsync();
        Assert.Equal(1, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        var viva = (await Contas()).Single(l => l.Status == StatusLancamento.EmAberto);

        // Falta na escala cancela a conta; virou atestado, volta
        var dia = Sistema.Domain.Equipe.Entities.EscalaDia.Criar(emp.Id, loja.Id, u.Id, ini.AddDays(5), "Falta", null, null);
        db.EscalasDia.Add(dia); await db.SaveChangesAsync();
        await job.FaltaAlteradaAsync(emp.Id, [(u.Id, dia.Data)]);
        Assert.DoesNotContain(await Contas(), l => l.Status == StatusLancamento.EmAberto);
        dia.Atualizar(loja.Id, "Atestado", null, null); await db.SaveChangesAsync();
        await job.FaltaAlteradaAsync(emp.Id, [(u.Id, dia.Data)]);
        viva = (await Contas()).Single(l => l.Status == StatusLancamento.EmAberto);

        // Paga: não mexe mais
        viva.Baixar(viva.ValorOriginal, DateTime.Today);
        Nota(NivelItem.Consistente); await db.SaveChangesAsync();
        Assert.Equal(0, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        Assert.Equal(3, (await Contas()).Count);
        Assert.NotEqual(cheio, viva.ValorOriginal);

        // Cancelada pelo gestor: não recria
        viva.EstornarPagamento(); viva.Cancelar(); await db.SaveChangesAsync();
        Assert.Equal(0, (await job.ArquivarAsync(emp.Id, ano, mes)).Contas);
        Assert.Equal(0, (await job.ArquivarAsync(emp.Id, ano, mes, soSemConta: true)).Contas);
        Assert.Equal(3, (await Contas()).Count);
    }
}
