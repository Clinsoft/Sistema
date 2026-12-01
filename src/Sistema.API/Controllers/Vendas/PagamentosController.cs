using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Application.Vendas.Commands;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Services;

namespace Sistema.API.Controllers.Vendas;

/// <summary>
/// Pagamento ONLINE da venda (Pix/cartão via Rede). Gera a cobrança, confirma por
/// consulta (polling) e recebe o webhook da Rede. Ao confirmar, FINALIZA a venda
/// (baixa estoque + NFC-e), de forma idempotente (webhook e polling não duplicam).
/// </summary>
[ApiController]
[Route("api/pagamentos")]
public class PagamentosController(
    IMediator mediator, SistemaDbContext db, RedeCobrancaService rede,
    Microsoft.Extensions.Configuration.IConfiguration config,
    ILogger<PagamentosController> logger) : ControllerBase
{
    /// <summary>Diz se a cobrança online da Rede está configurada (para a UI mostrar a opção).</summary>
    [HttpGet("rede/configurado")]
    [Authorize]
    public IActionResult Configurado() =>
        Ok(new { configurado = rede.Configurado, ambiente = rede.EhSandbox ? "sandbox" : "producao", metodos = new[] { "Pix" } });

    public record CriarPixRequest(decimal TaxaEntrega = 0, string? EntregaNome = null,
        string? EntregaTelefone = null, string? EntregaEndereco = null, int ExpiraHoras = 24);

    /// <summary>Gera a cobrança Pix de uma venda (já iniciada e com itens). A venda
    /// fica "aguardando pagamento"; retorna o copia-e-cola e o QR para enviar à cliente.</summary>
    [HttpPost("pix/venda/{vendaId:guid}")]
    [Authorize]
    public async Task<IActionResult> CriarPix(Guid vendaId, [FromBody] CriarPixRequest req, CancellationToken ct)
    {
        if (!rede.Configurado)
            return BadRequest(new { mensagem = "Pagamento Rede não configurado. Configure Rede:ClientId/ClientSecret no servidor." });

        var venda = await db.Vendas.Include(v => v.Itens).FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (venda.Status != StatusVenda.EmAberto)
            return BadRequest(new { mensagem = "Venda não está aberta para cobrança." });
        if (!venda.Itens.Any()) return BadRequest(new { mensagem = "Venda sem itens." });

        // Marca como entrega (taxa fora do fiscal) com os dados do cliente.
        venda.DefinirEntrega(req.TaxaEntrega, req.EntregaNome, req.EntregaTelefone, req.EntregaEndereco);

        var centavos = (long)Math.Round(venda.ValorAReceber * 100m, MidpointRounding.AwayFromZero);
        var expira = DateTime.Now.AddHours(Math.Clamp(req.ExpiraHoras, 1, 360));
        var reference = venda.Numero.Length > 50 ? venda.Numero[..50] : venda.Numero;

        try
        {
            var pix = await rede.CriarPixAsync(reference, centavos, expira, ct);
            venda.DefinirCobrancaOnline("Pix", pix.Tid, pix.CopiaCola);
            await db.SaveChangesAsync(ct);
            return Ok(new
            {
                vendaId, pix.Tid, copiaCola = pix.CopiaCola, qrCodeImage = pix.QrCodeImageBase64,
                valor = venda.ValorAReceber, numero = venda.Numero,
            });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Pagamentos] Falha ao gerar Pix da venda {Venda}", vendaId);
            return StatusCode(502, new { mensagem = $"Falha ao gerar o Pix na Rede: {ex.Message}" });
        }
    }

    /// <summary>Consulta o status do Pix na Rede e, se pago, confirma e finaliza a venda.</summary>
    [HttpGet("pix/venda/{vendaId:guid}/status")]
    [Authorize]
    public async Task<IActionResult> Status(Guid vendaId, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (string.IsNullOrEmpty(venda.CobrancaTid))
            return BadRequest(new { mensagem = "Venda sem cobrança Pix." });

        if (venda.CobrancaStatus == StatusCobrancaOnline.Pago || venda.Status == StatusVenda.Finalizada)
            return Ok(new { pago = true, status = "Pago" });

        try
        {
            var st = await rede.ConsultarStatusAsync(venda.CobrancaTid, ct);
            var aprovado = string.Equals(st.Status, "Approved", StringComparison.OrdinalIgnoreCase);
            if (aprovado) await ConfirmarEFinalizarAsync(vendaId, ct);
            return Ok(new { pago = aprovado, status = aprovado ? "Pago" : st.Status });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Pagamentos] Falha ao consultar Pix da venda {Venda}", vendaId);
            return Ok(new { pago = false, status = "Pending", aviso = "Não foi possível consultar agora." });
        }
    }

    public record RedeWebhook(string? id, string? merchantId, List<string>? events, WebhookData? data);
    public record WebhookData(string? txid, string? id, string? endToEndId);

    /// <summary>Webhook da Rede: notifica pagamento/devolução do Pix (PV.UPDATE_TRANSACTION_PIX = Pago).</summary>
    [HttpPost("rede/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> Webhook([FromBody] RedeWebhook body, CancellationToken ct)
    {
        // Autenticação opcional por header (cadastrada na Rede): Rede:WebhookToken.
        var tokenEsperado = config["Rede:WebhookToken"];
        if (!string.IsNullOrWhiteSpace(tokenEsperado))
        {
            var auth = Request.Headers["authorization"].ToString();
            if (!string.Equals(auth, tokenEsperado, StringComparison.Ordinal))
                return Unauthorized();
        }

        var tid = body?.data?.id;
        var ehPago = body?.events?.Any(e => e.Contains("UPDATE_TRANSACTION_PIX", StringComparison.OrdinalIgnoreCase)) ?? false;
        if (string.IsNullOrEmpty(tid) || !ehPago) return Ok(new { ignorado = true });

        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.CobrancaTid == tid, ct);
        if (venda is null) { logger.LogWarning("[Webhook Rede] TID {Tid} sem venda.", tid); return Ok(new { encontrada = false }); }

        await ConfirmarEFinalizarAsync(venda.Id, ct);
        return Ok(new { confirmada = true });
    }

    // Confirma o pagamento e finaliza a venda — IDEMPOTENTE (webhook + polling não duplicam).
    private async Task ConfirmarEFinalizarAsync(Guid vendaId, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return;
        if (venda.Status == StatusVenda.Finalizada || venda.CobrancaStatus == StatusCobrancaOnline.Pago)
            return; // já tratada

        // Finaliza com um pagamento Pix = o que a cliente pagou (produtos + taxa).
        // A blindagem do EmitirNFCeHandler mantém o vPag da NFC-e = total dos produtos.
        await mediator.Send(new FinalizarVendaCommand(vendaId,
            new List<PagamentoDto> { new("Pix", venda.ValorAReceber) }), ct);

        var tracked = await db.Vendas.FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (tracked is not null)
        {
            tracked.ConfirmarPagamentoOnline();
            if (tracked.EntregaStatus is null) tracked.AvancarEntrega(StatusEntrega.Pendente);
            await db.SaveChangesAsync(ct);
        }
    }
}
