using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Equipe;

namespace Sistema.Infrastructure.Jobs;

/// <summary>
/// Dia 10 dos meses ímpares (jan, mar, mai, jul, set, nov): gera a escala dos 2 meses seguintes
/// de cada loja que já usa escala (continua de onde parou). As colaboradoras recebem o pedido de aceite no sistema.
/// </summary>
public class GerarEscalaJob(SistemaDbContext db, GeradorEscalaService gerador, ILogger<GerarEscalaJob> logger)
{
    public async Task ExecutarAsync()
    {
        var hoje = DateTime.Today;
        if (hoje.Month % 2 == 0) return;
        var fim = new DateTime(hoje.Year, hoje.Month, 1).AddMonths(3).AddDays(-1);   // fim do 2º mês seguinte
        var lojas = await db.EscalasDia.AsNoTracking()
            .Where(e => e.Data >= hoje.AddDays(-60))
            .GroupBy(e => new { e.EmpresaId, e.LocalEstoqueId })
            .Select(g => new { g.Key.EmpresaId, g.Key.LocalEstoqueId, Ultimo = g.Max(x => x.Data) })
            .ToListAsync();
        foreach (var l in lojas)
        {
            var inicio = l.Ultimo.AddDays(1);
            if (inicio < hoje) inicio = hoje;
            if (inicio > fim) continue;
            try
            {
                var r = await gerador.GerarAsync(l.EmpresaId, l.LocalEstoqueId, inicio, fim);
                logger.LogInformation("Escala gerada loja {Loja}: {Ini:dd/MM}–{Fim:dd/MM}, {Dias} dias. {Avisos}",
                    l.LocalEstoqueId, inicio, fim, r.Dias, string.Join(" | ", r.Avisos));
            }
            catch (Exception ex) { logger.LogError(ex, "Falha ao gerar escala da loja {Loja}", l.LocalEstoqueId); }
        }
    }
}
