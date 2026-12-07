using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Jobs;

/// <summary>Todo dia: processo de admissão aberto que passou da data limite esperando a candidata
/// é cancelado pelo sistema (igual ao portal VR: "Cancelado pelo sistema").</summary>
public class AdmissaoPrazoJob(SistemaDbContext db, ILogger<AdmissaoPrazoJob> logger)
{
    public async Task ExecutarAsync()
    {
        var hoje = DateTime.Today;
        var vencidos = await db.AdmissoesProcesso
            .Where(p => p.Etapa != AdmissaoProcesso.EtConcluido && p.Etapa != AdmissaoProcesso.EtCancelado
                        && p.AguardandoQuem == "Candidato" && p.DataLimite < hoje)
            .ToListAsync();
        foreach (var p in vencidos) p.Cancelar("Sistema", "Prazo do processo expirou sem a candidata concluir.");
        if (vencidos.Count > 0) { await db.SaveChangesAsync(); logger.LogInformation("[Admissão] {N} processo(s) cancelado(s) por prazo", vencidos.Count); }
    }
}
