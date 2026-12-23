using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Application.Vendas.Commands;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Services;

namespace Sistema.Infrastructure.Jobs;

/// <summary>
/// Confirma no SERVIDOR as cobranças online (Pix / link de cartão da Rede) que ainda
/// aguardam pagamento — assim o PDV pode fechar a janela da cobrança e seguir vendendo.
/// Roda a cada minuto: consulta a Rede; se pago, FINALIZA a venda (idempotente). Depois
/// de <see cref="HorasExpirar"/>h sem pagamento, marca a cobrança como Expirada (aí a
/// limpeza de vendas em aberto pode descartá-la).
/// </summary>
public class CobrancaOnlineJob(SistemaDbContext db, IMediator mediator, RedeCobrancaService rede,
    ILogger<CobrancaOnlineJob> logger)
{
    public const int HorasExpirar = 48;

    [AutomaticRetry(Attempts = 0)]
    [DisableConcurrentExecution(120)]
    public async Task ExecutarAsync()
    {
        var limiteAntigo = DateTime.Now.AddDays(-7);
        var pendentes = await db.Vendas.AsNoTracking()
            .Where(v => v.CobrancaStatus == StatusCobrancaOnline.AguardandoPagamento
                     && v.Status == StatusVenda.EmAberto
                     && v.CobrancaTid != null
                     && v.DataHora > limiteAntigo)
            .Select(v => new { v.Id, v.Numero, v.CobrancaMetodo, v.CobrancaTid, v.DataHora })
            .ToListAsync();

        foreach (var p in pendentes)
        {
            try
            {
                var st = p.CobrancaMetodo == "Cartao"
                    ? await rede.ConsultarLinkAsync(p.CobrancaTid!)
                    : await rede.ConsultarPixAsync(p.CobrancaTid!);

                if (st.Pago)
                {
                    await ConfirmarEFinalizarAsync(p.Id, CancellationToken.None);
                    logger.LogInformation("[Cobrança] Venda {N} paga ({M}) — finalizada pelo job.", p.Numero, p.CobrancaMetodo);
                }
                else if (p.DataHora < DateTime.Now.AddHours(-HorasExpirar))
                {
                    var v = await db.Vendas.FirstAsync(x => x.Id == p.Id);
                    v.ExpirarCobrancaOnline();
                    await db.SaveChangesAsync();
                    logger.LogInformation("[Cobrança] Venda {N} sem pagamento há +{H}h — expirada.", p.Numero, HorasExpirar);
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[Cobrança] Falha ao consultar venda {N}.", p.Numero);
            }
        }
    }

    /// <summary>Finaliza a venda paga online (pagamento Pix = produtos + taxa). Idempotente:
    /// polling do PDV, webhook e este job podem chamar sem duplicar.</summary>
    public async Task ConfirmarEFinalizarAsync(Guid vendaId, CancellationToken ct, string forma = "Pix")
    {
        // TRAVA ATÔMICA: PDV (polling), webhook e este job podem chegar juntos. Só quem
        // conseguir virar Aguardando(0) → Pago(1) no banco finaliza — evita venda/NFC-e dupla.
        var ganhou = await db.Database.ExecuteSqlRawAsync(
            "UPDATE Vendas SET CobrancaStatus = 1 WHERE Id = {0} AND CobrancaStatus = 0 AND Status = 'EmAberto'",
            new object[] { vendaId }, ct);
        if (ganhou != 1) return; // já tratada (ou não está aguardando)

        var venda = await db.Vendas.AsNoTracking().FirstAsync(v => v.Id == vendaId, ct);
        try
        {
            // A blindagem do EmitirNFCeHandler mantém o vPag da NFC-e = total dos produtos.
            await mediator.Send(new FinalizarVendaCommand(vendaId,
                new List<PagamentoDto> { new(forma, venda.ValorAReceber) }), ct);
        }
        catch
        {
            // Não finalizou → devolve p/ Aguardando, a próxima rodada tenta de novo.
            await db.Database.ExecuteSqlRawAsync(
                "UPDATE Vendas SET CobrancaStatus = 0 WHERE Id = {0} AND Status = 'EmAberto'",
                new object[] { vendaId }, CancellationToken.None);
            throw;
        }

        var tracked = await db.Vendas.FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (tracked is not null && tracked.EntregaStatus is null)
        {
            tracked.AvancarEntrega(StatusEntrega.Pendente);
            await db.SaveChangesAsync(ct);
        }

        try { await Services.NumerosSorteService.GerarAutomaticoAsync(db, vendaId); }
        catch (Exception ex) { logger.LogError(ex, "[Sorteio] Falha ao gerar números da venda {Id}.", vendaId); }
    }
}
