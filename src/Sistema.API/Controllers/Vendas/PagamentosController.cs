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
    WhatsAppCloudApiService whats,
    Sistema.Infrastructure.Jobs.CobrancaOnlineJob cobrancaJob,
    Microsoft.Extensions.Configuration.IConfiguration config,
    ILogger<PagamentosController> logger) : ControllerBase
{
    /// <summary>Envia o Pix (copia-e-cola) ou o link de cartão da venda para o cliente
    /// pelo WhatsApp OFICIAL da loja (Cloud API). Exige a janela de 24h aberta (o cliente
    /// ter mandado mensagem recente); fora dela a Meta recusa texto livre.</summary>
    [HttpPost("venda/{vendaId:guid}/enviar-whatsapp")]
    [Authorize]
    public async Task<IActionResult> EnviarWhatsApp(Guid vendaId, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (string.IsNullOrWhiteSpace(venda.EntregaTelefone))
            return BadRequest(new { mensagem = "Entrega sem telefone do cliente." });
        if (string.IsNullOrEmpty(venda.CobrancaCopiaCola))
            return BadRequest(new { mensagem = "Venda sem cobrança para enviar." });

        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
                      .FirstOrDefaultAsync(c => c.EmpresaId == venda.EmpresaId && c.LocalEstoqueId == venda.LocalEstoqueId, ct)
              ?? await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
                      .FirstOrDefaultAsync(c => c.EmpresaId == venda.EmpresaId && c.LocalEstoqueId == null, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp da loja não configurado." });

        var valor = venda.Total + venda.TaxaEntrega;
        var nome = string.IsNullOrWhiteSpace(venda.EntregaNome) ? "" : $"{venda.EntregaNome}, ";
        var ehLink = venda.CobrancaMetodo is "Cartao" or "LinkManual";
        var texto = ehLink
            ? $"Olá {nome}aqui está o link para pagar seu pedido de R$ {valor:0.00} (cartão ou Pix):\n{venda.CobrancaCopiaCola}"
            : $"Olá {nome}pague seu pedido de R$ {valor:0.00} via Pix. O código copia e cola vem na próxima mensagem — é só tocar e segurar para copiar.";

        // Telefone no MESMO formato da caixa de entrada (55 + DDD + número), senão abre conversa duplicada.
        var fone = new string(venda.EntregaTelefone.Where(char.IsDigit).ToArray());
        if (!fone.StartsWith("55") && fone.Length is 10 or 11) fone = "55" + fone;
        var nomeContato = string.IsNullOrWhiteSpace(venda.EntregaNome) ? null : venda.EntregaNome;

        // Grava o que foi enviado na conversa da loja (inbox), igual ao chat.
        async Task RegistrarNaConversa(string conteudo, string? wamId)
        {
            db.MensagensWhatsApp.Add(Sistema.Domain.WhatsApp.Entities.MensagemWhatsApp.Enviar(
                venda.EmpresaId, fone, nomeContato, conteudo, wamId, localEstoqueId: cfg.LocalEstoqueId));
            await db.SaveChangesAsync(ct);
        }

        var (ok, wam1, erro) = await whats.EnviarTexto(cfg.PhoneNumberId, cfg.AccessToken, fone, texto);
        if (ok)
        {
            await RegistrarNaConversa(texto, wam1);
            // Pix: o código vai SOZINHO numa 2ª mensagem, para a cliente copiar com um toque.
            if (!ehLink)
            {
                var (ok2, wam2, _) = await whats.EnviarTexto(cfg.PhoneNumberId, cfg.AccessToken, fone, venda.CobrancaCopiaCola!);
                if (ok2) await RegistrarNaConversa(venda.CobrancaCopiaCola!, wam2);
            }
            return Ok(new { enviado = true, via = "texto" });
        }

        // Fora da janela de 24h a Meta recusa texto livre → usa o template aprovado
        // (UTILITY "link_pagamento_pedido": {{1}}=nome, {{2}}=valor, {{3}}=link/código).
        var vars = new[] { string.IsNullOrWhiteSpace(venda.EntregaNome) ? "cliente" : venda.EntregaNome!,
                           valor.ToString("0.00"), venda.CobrancaCopiaCola };
        var (okT, wamT, erroT) = await whats.EnviarTemplate(cfg.PhoneNumberId, cfg.AccessToken,
            fone, "link_pagamento_pedido", "pt_BR", vars);
        if (okT)
        {
            await RegistrarNaConversa(
                $"Olá {vars[0]}! Para pagar seu pedido de R$ {vars[1]}, acesse o link a seguir: {vars[2]} (cartão ou Pix). Obrigado por comprar com a gente!", wamT);
            return Ok(new { enviado = true, via = "template" });
        }

        return StatusCode(502, new { mensagem =
            $"WhatsApp da loja não enviou (texto: {erro}; template: {erroT}). " +
            "Se o template ainda está em análise na Meta, aguarde a aprovação — ou use 'Copiar' e mande manualmente." });
    }

    /// <summary>Diz quais cobranças online da Rede estão configuradas (para a UI mostrar as opções).</summary>
    [HttpGet("rede/configurado")]
    [Authorize]
    public IActionResult Configurado() =>
        Ok(new
        {
            pix = rede.Configurado,
            cartao = rede.LinkConfigurado,
            configurado = rede.Configurado || rede.LinkConfigurado,
            ambiente = rede.EhSandbox ? "sandbox" : "producao",
        });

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

    /// <summary>Cria um Link de Pagamento (cartão de crédito + Pix) de uma venda. A venda
    /// fica "aguardando pagamento"; retorna a URL do link para enviar à cliente.</summary>
    [HttpPost("link/venda/{vendaId:guid}")]
    [Authorize]
    public async Task<IActionResult> CriarLink(Guid vendaId, [FromBody] CriarPixRequest req, CancellationToken ct)
    {
        if (!rede.LinkConfigurado)
            return BadRequest(new { mensagem = "Link de pagamento (cartão) não configurado no servidor." });

        var venda = await db.Vendas.Include(v => v.Itens).FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (venda.Status != StatusVenda.EmAberto) return BadRequest(new { mensagem = "Venda não está aberta para cobrança." });
        if (!venda.Itens.Any()) return BadRequest(new { mensagem = "Venda sem itens." });

        venda.DefinirEntrega(req.TaxaEntrega, req.EntregaNome, req.EntregaTelefone, req.EntregaEndereco);
        var expira = DateTime.Now.AddHours(Math.Clamp(req.ExpiraHoras, 1, 360));
        try
        {
            var link = await rede.CriarLinkAsync(venda.Numero, venda.ValorAReceber, expira, $"Pedido {venda.Numero}", ct);
            venda.DefinirCobrancaOnline("Cartao", link.PaymentLinkId, link.Url);
            await db.SaveChangesAsync(ct);
            return Ok(new { vendaId, paymentLinkId = link.PaymentLinkId, url = link.Url, valor = venda.ValorAReceber, numero = venda.Numero });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Pagamentos] Falha ao gerar Link da venda {Venda}", vendaId);
            return StatusCode(502, new { mensagem = $"Falha ao gerar o link na Rede: {ex.Message}" });
        }
    }

    public record LinkManualRequest(string Url, decimal TaxaEntrega = 0, string? EntregaNome = null,
        string? EntregaTelefone = null, string? EntregaEndereco = null);

    /// <summary>Link de pagamento gerado À MÃO no portal da Rede (meu.userede.com.br/link-pagamento).
    /// A venda fica "aguardando pagamento" com o link guardado; sem integração, a confirmação
    /// é MANUAL (atendente confere no portal e clica "Confirmar pagamento" em Entregas).</summary>
    [HttpPost("link-manual/venda/{vendaId:guid}")]
    [Authorize]
    public async Task<IActionResult> LinkManual(Guid vendaId, [FromBody] LinkManualRequest req, CancellationToken ct)
    {
        var url = (req.Url ?? "").Trim();
        if (!Uri.TryCreate(url, UriKind.Absolute, out var u) || (u.Scheme != "https" && u.Scheme != "http"))
            return BadRequest(new { mensagem = "Cole o link completo gerado na Rede (começa com https://)." });

        var venda = await db.Vendas.Include(v => v.Itens).FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (venda.Status != StatusVenda.EmAberto) return BadRequest(new { mensagem = "Venda não está aberta para cobrança." });
        if (!venda.Itens.Any()) return BadRequest(new { mensagem = "Venda sem itens." });

        venda.DefinirEntrega(req.TaxaEntrega, req.EntregaNome, req.EntregaTelefone, req.EntregaEndereco);
        venda.DefinirCobrancaOnline("LinkManual", null, url);
        await db.SaveChangesAsync(ct);
        return Ok(new { vendaId, url, valor = venda.ValorAReceber, numero = venda.Numero });
    }

    public record ConfirmarManualRequest(string Forma = "CartaoCredito");

    /// <summary>Confirma À MÃO o pagamento de uma cobrança por link manual (atendente conferiu
    /// no portal da Rede). Finaliza a venda (estoque + NFC-e) com a mesma trava atômica.</summary>
    [HttpPost("venda/{vendaId:guid}/confirmar-manual")]
    [Authorize]
    public async Task<IActionResult> ConfirmarManual(Guid vendaId, [FromBody] ConfirmarManualRequest req, CancellationToken ct)
    {
        if (req.Forma is not ("CartaoCredito" or "CartaoDebito" or "Pix"))
            return BadRequest(new { mensagem = "Forma inválida." });
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (venda.Status != StatusVenda.EmAberto || venda.CobrancaStatus != StatusCobrancaOnline.AguardandoPagamento)
            return BadRequest(new { mensagem = "Essa cobrança não está mais aguardando pagamento." });

        await cobrancaJob.ConfirmarEFinalizarAsync(vendaId, ct, req.Forma);
        logger.LogInformation("[Pagamentos] Venda {Numero} confirmada MANUALMENTE ({Forma}) por {User}.",
            venda.Numero, req.Forma, User.Identity?.Name);
        return Ok(new { confirmada = true, mensagem = "Pagamento confirmado — venda finalizada." });
    }

    /// <summary>Consulta o status da cobrança online (Pix ou Link) e, se paga, confirma e finaliza a venda.</summary>
    [HttpGet("venda/{vendaId:guid}/status")]
    [Authorize]
    public async Task<IActionResult> Status(Guid vendaId, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (string.IsNullOrEmpty(venda.CobrancaTid))
            return BadRequest(new { mensagem = "Venda sem cobrança online." });

        if (venda.CobrancaStatus == StatusCobrancaOnline.Pago || venda.Status == StatusVenda.Finalizada)
            return Ok(new { pago = true, status = "Pago" });

        try
        {
            var st = venda.CobrancaMetodo == "Cartao"
                ? await rede.ConsultarLinkAsync(venda.CobrancaTid, ct)
                : await rede.ConsultarPixAsync(venda.CobrancaTid, ct);
            if (st.Pago) await ConfirmarEFinalizarAsync(vendaId, ct);
            return Ok(new { pago = st.Pago, status = st.Pago ? "Pago" : st.Status });
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "[Pagamentos] Falha ao consultar cobrança da venda {Venda}", vendaId);
            return Ok(new { pago = false, status = "Pending", aviso = "Não foi possível consultar agora." });
        }
    }

    /// <summary>Cancela a cobrança online que ainda aguarda pagamento (cliente desistiu / gerada errado).
    /// Antes confere na Rede: se já estiver paga, CONFIRMA em vez de cancelar (não perde venda paga).</summary>
    [HttpPost("venda/{vendaId:guid}/cancelar-cobranca")]
    [Authorize]
    public async Task<IActionResult> CancelarCobranca(Guid vendaId, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (venda.Status != StatusVenda.EmAberto || venda.CobrancaStatus != StatusCobrancaOnline.AguardandoPagamento)
            return BadRequest(new { mensagem = "Essa cobrança não está mais aguardando pagamento." });

        if (!string.IsNullOrEmpty(venda.CobrancaTid))
        {
            try
            {
                var st = venda.CobrancaMetodo == "Cartao"
                    ? await rede.ConsultarLinkAsync(venda.CobrancaTid, ct)
                    : await rede.ConsultarPixAsync(venda.CobrancaTid, ct);
                if (st.Pago)
                {
                    await ConfirmarEFinalizarAsync(vendaId, ct);
                    return Ok(new { cancelada = false, pago = true,
                        mensagem = "A cliente JÁ PAGOU — a venda foi confirmada em vez de cancelada." });
                }
            }
            catch (Exception ex)
            {
                logger.LogWarning(ex, "[Pagamentos] Não consultou a Rede antes de cancelar {Venda}", vendaId);
                return StatusCode(502, new { mensagem = "Não consegui confirmar com a Rede se já foi pago. Tente de novo em instantes." });
            }
        }

        // Atômico: só cancela se continuar Aguardando (o job pode ter confirmado nesse meio-tempo).
        var n = await db.Database.ExecuteSqlRawAsync(
            "UPDATE Vendas SET CobrancaStatus = 3 WHERE Id = {0} AND CobrancaStatus = 0 AND Status = 'EmAberto'",
            new object[] { vendaId }, ct);
        if (n != 1) return Ok(new { cancelada = false, pago = true, mensagem = "A cobrança acabou de ser paga — venda confirmada." });

        logger.LogInformation("[Pagamentos] Cobrança da venda {Numero} cancelada por {User}.", venda.Numero, User.Identity?.Name);
        return Ok(new { cancelada = true, mensagem = "Cobrança cancelada." });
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
    // Mesma rotina do job (trava atômica no banco — PDV/webhook/job não duplicam).
    private Task ConfirmarEFinalizarAsync(Guid vendaId, CancellationToken ct)
        => cobrancaJob.ConfirmarEFinalizarAsync(vendaId, ct);
}
