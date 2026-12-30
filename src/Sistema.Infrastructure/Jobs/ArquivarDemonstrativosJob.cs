using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Domain.Desempenho.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Desempenho;

namespace Sistema.Infrastructure.Jobs;

/// <summary>Arquiva automaticamente todo mês o demonstrativo de premiação (PDF + valores
/// congelados) de cada colaborador, referente ao mês anterior. Idempotente (upsert).
/// Quem está com a apuração concluída (avaliação + elegibilidade salvas) e tem prêmio ganha a conta
/// em Contas a Pagar, com vencimento na data do regulamento.</summary>
public class ArquivarDemonstrativosJob(SistemaDbContext db, PremiacaoCalculoService calc,
    ILogger<ArquivarDemonstrativosJob> logger)
{
    private static string BaseUrl => Branding.BrandingRuntime.Atual.PublicBaseUrl;

    /// <summary>Roda mensalmente: arquiva o mês anterior para todas as empresas.</summary>
    public async Task ExecutarAsync()
    {
        var comp = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1).AddMonths(-1);
        var empresas = await db.Empresas.AsNoTracking().Select(e => e.Id).ToListAsync();
        var total = 0;
        foreach (var empresaId in empresas)
        {
            total += (await ArquivarAsync(empresaId, comp.Year, comp.Month)).Arquivados;
            // Rede de segurança: mês cujo pagamento vence neste mês e ainda ficou alguém sem conta.
            var paga = comp.AddMonths(-1);
            await ArquivarAsync(empresaId, paga.Year, paga.Month, soSemConta: true);
        }
        logger.LogInformation("[Premiação] Arquivados {N} demonstrativos de {Mes:00}/{Ano}.", total, comp.Month, comp.Year);
    }

    /// <summary>Arquiva (ou reprocessa) uma competência — toda a empresa ou só um colaborador — e acerta as contas a pagar.</summary>
    public async Task<(int Arquivados, int Contas)> ArquivarAsync(Guid empresaId, int ano, int mes,
        Guid? colaboradorId = null, bool soSemConta = false)
    {
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == empresaId);
        if (empresa is null) return (0, 0);
        var linhas = await calc.CalcularAsync(empresaId, ano, mes, colaboradorId);
        var doc = DocumentoPremio(ano, mes);
        var contas = await db.LancamentosFinanceiros.Where(l => l.EmpresaId == empresaId
            && l.Tipo == TipoLancamento.ContaPagar && l.DocumentoOrigem == doc).ToListAsync();
        var concluidos = (await db.ApuracoesPremiacao.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.Ano == ano && a.Mes == mes).Select(a => a.ColaboradorId).ToListAsync()).ToHashSet();
        if (soSemConta)
            linhas = linhas.Where(l => l.Res.Premio > 0 && concluidos.Contains(l.Res.ColaboradorId)
                && !contas.Any(c => c.ColaboradorId == l.Res.ColaboradorId)).ToList();
        if (linhas.Count == 0) return (0, 0);
        var ativos = (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && u.Ativo)
            .Select(u => u.Id).ToListAsync()).ToHashSet();
        var lancadas = 0;

        var existentes = await db.DemonstrativosArquivados
            .Where(x => x.EmpresaId == empresaId && x.Ano == ano && x.Mes == mes).ToListAsync();

        foreach (var linha in linhas)
        {
            var r = linha.Res;
            var url = $"{BaseUrl}/api/premiacao/verificar/premio?empresaId={empresaId}&ano={ano}&mes={mes}&colaboradorId={r.ColaboradorId}";
            var pdf = calc.GerarDemonstrativoPdf(linha, empresa.RazaoSocial ?? "", ano, mes, url);
            var e = existentes.FirstOrDefault(x => x.ColaboradorId == r.ColaboradorId);
            if (e is null)
                db.DemonstrativosArquivados.Add(DemonstrativoArquivado.Criar(empresaId, r.ColaboradorId, r.Colaborador, ano, mes, r.Premio, pdf));
            else
                e.Atualizar(r.Premio, pdf);
            if (AcertarConta(empresaId, ano, mes, linha, contas.Where(c => c.ColaboradorId == r.ColaboradorId).ToList(),
                    concluidos.Contains(r.ColaboradorId) && r.SemanasAvaliadas > 0, ativos.Contains(r.ColaboradorId))) lancadas++;
        }
        await db.SaveChangesAsync();
        return (linhas.Count, lancadas);
    }

    /// <summary>Falta lançada (ou retirada) na escala de um mês já encerrado e ainda não pago: refaz o demonstrativo
    /// e acerta a conta do prêmio. No mês corrente não há o que refazer — o cálculo lê a escala na hora.</summary>
    public async Task FaltaAlteradaAsync(Guid empresaId, IEnumerable<(Guid ColaboradorId, DateTime Data)> dias)
    {
        var mesAtual = new DateTime(DateTime.Today.Year, DateTime.Today.Month, 1);
        foreach (var (colab, ano, mes) in dias.Where(d => d.Data < mesAtual)
            .Select(d => (d.ColaboradorId, d.Data.Year, d.Data.Month)).Distinct().ToList())
            if (CalculoPremiacao.DataPagamento(ano, mes) >= DateTime.Today)
                await ArquivarAsync(empresaId, ano, mes, colab);
    }

    public static string DocumentoPremio(int ano, int mes) => $"PREMIO {ano}-{mes:00}";
    private const string ObsCancelada = "Cancelada pelo sistema: prêmio zerado na apuração.";

    /// <summary>Cria, atualiza ou cancela a conta do prêmio. Nunca mexe em conta paga (nem parcial) e não recria a
    /// que o gestor cancelou. Retorna true se a conta foi criada ou alterada para o valor do prêmio.</summary>
    private bool AcertarConta(Guid empresaId, int ano, int mes, PremiacaoLinha linha, List<LancamentoFinanceiro> contas,
        bool concluida, bool ativo)
    {
        var r = linha.Res;
        var viva = contas.FirstOrDefault(c => c.Status != StatusLancamento.Cancelado);
        if (viva is not null && viva.Status != StatusLancamento.EmAberto) return false;
        if (r.Premio <= 0)
        {
            if (viva is null) return false;
            viva.Cancelar();
            viva.DefinirClassificacao(viva.Categoria, viva.ClienteNome, ObsCancelada);
            return false;
        }
        if (viva is not null)
        {
            if (viva.ValorOriginal == r.Premio) return false;
            viva.Editar(viva.Descricao, r.Premio, viva.DataVencimento, viva.Observacao);
            return true;
        }
        var venc = CalculoPremiacao.DataPagamento(ano, mes);
        var mesFechado = new DateTime(ano, mes, 1).AddMonths(1) <= DateTime.Today;
        if (!concluida || !ativo || !mesFechado || venc < DateTime.Today.AddDays(-30)   // mês antigo: já foi pago por fora
            || contas.Any(c => c.Observacao != ObsCancelada)) return false;
        var l = LancamentoFinanceiro.Criar(empresaId, TipoLancamento.ContaPagar, $"Premiação {mes:00}/{ano} — {r.Colaborador}",
            r.Premio, venc, documentoOrigem: DocumentoPremio(ano, mes), colaboradorId: r.ColaboradorId, localEstoqueId: linha.LocalEstoqueId);
        l.DefinirClassificacao("Pessoas", r.Colaborador, $"Prêmio por desempenho das vendas de {mes:00}/{ano}.");
        db.LancamentosFinanceiros.Add(l);
        return true;
    }
}
