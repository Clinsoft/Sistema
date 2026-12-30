using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Jobs;

/// <summary>A cada hora: atestado marcado pelo RH cuja colaboradora não enviou o arquivo em 48h vira Falta.</summary>
public class AtestadoPrazoJob(SistemaDbContext db, ArquivarDemonstrativosJob premiacao, ILogger<AtestadoPrazoJob> logger)
{
    public async Task ExecutarAsync()
    {
        var agora = DateTime.UtcNow;
        var vencidos = await db.EscalasDia
            .Where(e => e.Tipo == "Atestado" && e.AtestadoArquivo == null && e.AtestadoPrazo != null && e.AtestadoPrazo < agora)
            .ToListAsync();
        foreach (var e in vencidos) e.ConverterEmFalta();
        if (vencidos.Count == 0) return;
        await db.SaveChangesAsync();
        foreach (var g in vencidos.GroupBy(e => e.EmpresaId))
            await premiacao.FaltaAlteradaAsync(g.Key, g.Select(e => (e.UsuarioId, e.Data)));
        logger.LogInformation("Atestado vencido sem anexo convertido em falta: {Qtd}", vencidos.Count);
    }
}
