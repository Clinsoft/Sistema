using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Equipe;

/// <summary>Efeitos do desligamento: prazo da rescisão, retirada da escala e bloqueio do acesso.</summary>
public static class DesligamentoService
{
    /// <summary>
    /// Data em que começam os 10 dias: a do pedido de demissão / da dispensa. No aviso trabalhado o contrato
    /// só termina no último dia de trabalho, então conta dele (art. 477, § 6º).
    /// </summary>
    public static DateTime InicioPrazo(ChecklistDesligamento c)
        => c.Aviso == "Trabalhado" ? c.DataSaida.Date : (c.DataComunicacao ?? c.DataSaida).Date;

    /// <summary>10 dias corridos; se cair em sábado, domingo ou feriado, antecipa para o dia útil anterior.</summary>
    public static DateTime Prazo(DateTime inicio, IReadOnlySet<DateTime> feriados)
    {
        var d = inicio.Date.AddDays(10);
        while (d.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday || feriados.Contains(d)
               || (d.Month == 1 && d.Day == 1) || (d.Month == 12 && d.Day == 25)) d = d.AddDays(-1);
        return d;
    }

    public static async Task<HashSet<DateTime>> Feriados(SistemaDbContext db, Guid empresaId, Guid? loja, CancellationToken ct = default)
        => (await db.Feriados.AsNoTracking().Where(f => f.EmpresaId == empresaId && (f.LocalEstoqueId == null || f.LocalEstoqueId == loja))
            .Select(f => f.Data).ToListAsync(ct)).Select(d => d.Date).ToHashSet();

    /// <summary>
    /// Tira da escala os dias depois da saída (mantém dia com atestado anexado, que é documento) e, se a saída
    /// já aconteceu, desativa o acesso. Não salva: quem chama faz o SaveChanges.
    /// </summary>
    public static async Task<(int DiasRemovidos, bool Desativado)> AplicarAsync(SistemaDbContext db, ChecklistDesligamento c, DateTime hoje, CancellationToken ct = default)
    {
        var dias = await db.EscalasDia.Where(e => e.EmpresaId == c.EmpresaId && e.UsuarioId == c.UsuarioId
            && e.Data > c.DataSaida && e.AtestadoArquivo == null).ToListAsync(ct);
        db.EscalasDia.RemoveRange(dias);
        db.EscalasTarefaSemana.RemoveRange(await db.EscalasTarefaSemana.Where(t => t.EmpresaId == c.EmpresaId
            && t.UsuarioId == c.UsuarioId && t.InicioSemana > c.DataSaida).ToListAsync(ct));

        var saiu = c.DataSaida.Date < hoje || (c.DataSaida.Date == hoje && c.Aviso != "Trabalhado");
        var u = await db.Usuarios.FirstOrDefaultAsync(x => x.Id == c.UsuarioId && x.EmpresaId == c.EmpresaId, ct);
        if (saiu && u is { Ativo: true }) u.Desativar();
        return (dias.Count, u is { Ativo: false });
    }
}

/// <summary>Todo dia de madrugada: quem cumpriu o aviso e já saiu perde o acesso e sai da escala.</summary>
public class DesligamentoJob(SistemaDbContext db, ILogger<DesligamentoJob> logger)
{
    public async Task ExecutarAsync()
    {
        var hoje = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).Date;
        // Só desligamentos em aberto de quem ainda está ativa e saiu há pouco: não mexe em quem foi readmitida depois.
        var desde = hoje.AddDays(-5);
        var lista = await (from c in db.ChecklistsDesligamento
                           join u in db.Usuarios on c.UsuarioId equals u.Id
                           where u.Ativo && !c.Concluido && c.DataSaida < hoje && c.DataSaida >= desde
                               && (u.DataAdmissao == null || u.DataAdmissao <= c.DataSaida)
                           select c).ToListAsync();
        foreach (var c in lista) await DesligamentoService.AplicarAsync(db, c, hoje);
        if (lista.Count == 0) return;
        await db.SaveChangesAsync();
        logger.LogInformation("Desligamento aplicado (acesso e escala): {Qtd}", lista.Count);
    }
}
