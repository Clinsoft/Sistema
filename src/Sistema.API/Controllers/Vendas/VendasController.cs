using MediatR;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Sistema.API.Extensions;
using Microsoft.EntityFrameworkCore;
using Sistema.Application.Vendas.Commands;
using Sistema.Application.Vendas.Queries;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Services;

namespace Sistema.API.Controllers.Vendas;

[ApiController]
[Route("api/vendas")]
[Authorize]
public class VendasController(IMediator mediator, SistemaDbContext db, ILogger<VendasController> logger) : ControllerBase
{
    /// <summary>Inicia uma nova venda no PDV.</summary>
    [HttpPost("iniciar")]
    public async Task<IActionResult> Iniciar([FromBody] IniciarVendaCommand cmd, CancellationToken ct)
    {
        var id = await mediator.Send(cmd, ct);
        return Ok(new { id });
    }

    /// <summary>Adiciona um item à venda aberta.</summary>
    [HttpPost("{id:guid}/itens")]
    public async Task<IActionResult> AdicionarItem(Guid id, [FromBody] AdicionarItemRequest req, CancellationToken ct)
    {
        await mediator.Send(new AdicionarItemVendaCommand(id, req.ProdutoId, req.Quantidade, req.PrecoUnitario, req.PercentualDesconto, req.DescontoValor, req.TotalInformado), ct);
        return NoContent();
    }

    /// <summary>
    /// Finaliza a venda e emite a NFC-e automaticamente.
    /// O QR Code retornado deve ser exibido na tela do PDV para o consumidor consultar.
    /// </summary>
    [HttpPost("{id:guid}/finalizar")]
    public async Task<IActionResult> Finalizar(Guid id, [FromBody] FinalizarVendaRequest req, CancellationToken ct)
    {
        var resultado = await mediator.Send(
            new FinalizarVendaCommand(id, req.Pagamentos, req.CpfCnpjConsumidor, req.CashbackUsado,
                req.EhEntrega, req.TaxaEntrega, req.EntregaNome, req.EntregaTelefone, req.EntregaEndereco), ct);

        // Após o MediatR publicar o VendaFinalizadaEvent, o EmitirNFCeHandler já salvou a NFC-e
        // (despacho síncrono no SaveChanges). Buscamos os dados da nota para retornar ao PDV.
        string? qrCode = null;
        string? chaveAcesso = null;
        bool nfceAutorizada = false;
        bool imprimirAutomatico = false;
        if (resultado.NotaFiscalId.HasValue)
        {
            var nota = await db.NotasFiscais.AsNoTracking()
                .FirstOrDefaultAsync(n => n.Id == resultado.NotaFiscalId.Value, ct);
            if (nota is not null)
            {
                nfceAutorizada = nota.Status == StatusNF.Autorizada;
                // QR/chave só fazem sentido quando a nota foi autorizada.
                qrCode = nfceAutorizada ? nota.QrCode : null;
                chaveAcesso = nfceAutorizada ? nota.ChaveAcesso : null;

                var cfg = await db.ConfiguracoesFiscais.AsNoTracking()
                    .FirstOrDefaultAsync(c => c.EmpresaId == nota.EmpresaId, ct);
                imprimirAutomatico = cfg?.ImprimirAutomaticamenteNFCe ?? false;
            }
        }

        // Números da sorte: a venda já está gravada, então falha aqui não pode virar erro de venda.
        List<NumerosGerados> sorteio = [];
        try { sorteio = await NumerosSorteService.GerarAutomaticoAsync(db, id); }
        catch (Exception ex) { logger.LogError(ex, "[Sorteio] Falha ao gerar números da venda {Id}.", id); }

        return Ok(new
        {
            sorteio,
            resultado.Numero, resultado.Total, resultado.Troco, resultado.NotaFiscalId,
            qrCode, chaveAcesso, nfceAutorizada, imprimirAutomatico,
            resultado.EhEntrega, resultado.TaxaEntrega, resultado.ValorAReceber, vendaId = id,
        });
    }

    /// <summary>Lista as ENTREGAS (vendas com entrega) do dia/loja para a gestão logística.</summary>
    [HttpGet("entregas")]
    public async Task<IActionResult> Entregas([FromQuery] Guid empresaId,
        [FromQuery] DateTime? inicio, [FromQuery] DateTime? fim, [FromQuery] string? status,
        [FromQuery] Guid? localEstoqueId = null,
        CancellationToken ct = default)
    {
        var ini = (inicio ?? DateTime.Today).Date;
        var f = (fim ?? DateTime.Today).Date.AddDays(1);

        // Finalizadas + as que aguardam pagamento online (Pix/link) — o PDV pode fechar a
        // janela da cobrança; a confirmação roda no servidor (CobrancaOnlineJob).
        var q = db.Vendas.AsNoTracking().Where(v => v.EmpresaId == empresaId && v.EhEntrega
            && (v.Status == Domain.Vendas.Entities.StatusVenda.Finalizada
                || (v.Status == Domain.Vendas.Entities.StatusVenda.EmAberto
                    && v.CobrancaStatus == Domain.Vendas.Entities.StatusCobrancaOnline.AguardandoPagamento))
            && v.DataHora >= ini && v.DataHora < f);
        if (status == "AguardandoPagamento")
        {
            q = q.Where(v => v.Status == Domain.Vendas.Entities.StatusVenda.EmAberto);
            status = null;
        }

        // Atendente só vê as entregas da própria loja.
        if (User.EhAtendente())
        {
            var loja = User.LojaClaim() ?? Guid.Empty;
            q = q.Where(v => v.LocalEstoqueId == loja);
        }
        // Gestor: segue a loja escolhida no topo (sem loja = todas).
        else if (localEstoqueId is { } lojaSel && lojaSel != Guid.Empty)
            q = q.Where(v => v.LocalEstoqueId == lojaSel);
        if (!string.IsNullOrWhiteSpace(status) &&
            Enum.TryParse<Domain.Vendas.Entities.StatusEntrega>(status, out var st))
            q = q.Where(v => v.EntregaStatus == st);

        var lista = await q.OrderByDescending(v => v.DataHora)
            .Select(v => new
            {
                v.Id, v.Numero, v.DataHora,
                v.EntregaNome, v.EntregaTelefone, v.EntregaEndereco,
                v.TaxaEntrega, produtos = v.Total, valorAReceber = v.Total + v.TaxaEntrega,
                status = v.EntregaStatus != null ? v.EntregaStatus.ToString() : "Pendente",
                v.LocalEstoqueId,
                loja = db.LocaisEstoque.Where(l => l.Id == v.LocalEstoqueId).Select(l => l.Nome).FirstOrDefault(),
                // Pagamento online: aguardando (ainda não pagou) / pago pela Rede / (ambos false = pago no caixa)
                aguardandoPagamento = v.Status == Domain.Vendas.Entities.StatusVenda.EmAberto,
                pagoOnline = v.CobrancaStatus == Domain.Vendas.Entities.StatusCobrancaOnline.Pago,
                v.CobrancaMetodo,
            }).ToListAsync(ct);
        return Ok(lista);
    }

    public record EntregaStatusRequest(string Status);

    /// <summary>Avança o estado logístico de uma entrega (Pendente/SaiuParaEntrega/Entregue/Cancelada).</summary>
    [HttpPost("{id:guid}/entrega/status")]
    public async Task<IActionResult> AtualizarStatusEntrega(Guid id, [FromBody] EntregaStatusRequest req, CancellationToken ct)
    {
        if (!Enum.TryParse<Domain.Vendas.Entities.StatusEntrega>(req.Status, out var st))
            return BadRequest(new { mensagem = "Status inválido." });
        var venda = await db.Vendas.FirstOrDefaultAsync(v => v.Id == id, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });
        if (!venda.EhEntrega) return BadRequest(new { mensagem = "Esta venda não é uma entrega." });
        venda.AvancarEntrega(st);
        await db.SaveChangesAsync(ct);
        return Ok(new { mensagem = $"Entrega: {st}." });
    }

    /// <summary>Lista vendas por período, com nome do cliente e filtro opcional por status.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar(
        [FromQuery] Guid empresaId,
        [FromQuery] DateTime inicio,
        [FromQuery] DateTime fim,
        [FromQuery] string? status,
        CancellationToken ct = default)
    {
        // Colaborador só consulta as vendas do DIA, seja qual for o período pedido.
        if (!User.IsInRole("Administrador") && !User.IsInRole("Gerente")
            && !User.IsInRole("Financeiro") && !User.IsInRole("Contador"))
            inicio = fim = DateTime.Today;

        IEnumerable<VendaResumoDto> resultado =
            await mediator.Send(new ListarVendasQuery(empresaId, inicio, fim), ct);

        if (!string.IsNullOrEmpty(status))
            resultado = resultado.Where(v => v.Status == status);

        // Atendente só enxerga as vendas da própria loja.
        if (User.EhAtendente())
        {
            var lojaAtendente = User.LojaClaim() ?? Guid.Empty;
            resultado = resultado.Where(v => v.LocalEstoqueId == lojaAtendente);
        }

        var lista = resultado.ToList();
        var clienteIds = lista.Where(v => v.ClienteId.HasValue)
            .Select(v => v.ClienteId!.Value).Distinct().ToList();
        var nomes = clienteIds.Count > 0
            ? await db.Clientes.AsNoTracking()
                .Where(c => clienteIds.Contains(c.Id))
                .ToDictionaryAsync(c => c.Id, c => c.Nome, ct)
            : new Dictionary<Guid, string>();

        var localIds = lista.Select(v => v.LocalEstoqueId).Distinct().ToList();
        var lojas = await db.LocaisEstoque.AsNoTracking()
            .Where(l => localIds.Contains(l.Id))
            .ToDictionaryAsync(l => l.Id, l => l.Nome, ct);

        return Ok(lista.Select(v => new
        {
            v.Id, v.Numero, v.DataHora, v.Status, v.ClienteId,
            clienteNome = v.ClienteId.HasValue && nomes.TryGetValue(v.ClienteId.Value, out var n) ? n : null,
            v.Total, v.TotalPago, v.Troco, v.QtdItens,
            v.LocalEstoqueId,
            loja = lojas.GetValueOrDefault(v.LocalEstoqueId, "—")
        }));
    }

    /// <summary>Detalhe completo de uma venda: itens, pagamentos e totais.</summary>
    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Detalhe(Guid id, CancellationToken ct)
    {
        var venda = await db.Vendas.AsNoTracking()
            .Include(v => v.Itens)
            .Include(v => v.Pagamentos)
            .FirstOrDefaultAsync(v => v.Id == id, ct);
        if (venda is null) return NotFound(new { mensagem = "Venda não encontrada." });

        string? clienteNome = null;
        if (venda.ClienteId.HasValue)
            clienteNome = await db.Clientes.AsNoTracking()
                .Where(c => c.Id == venda.ClienteId.Value)
                .Select(c => c.Nome).FirstOrDefaultAsync(ct);

        return Ok(new
        {
            venda.Id, venda.Numero, status = venda.Status.ToString(),
            venda.DataHora, venda.SubTotal, venda.TotalDesconto, venda.TotalAcrescimo,
            venda.Total, venda.TotalPago, venda.Troco, venda.Observacao,
            venda.CpfCnpjConsumidor, venda.ClienteId, clienteNome,
            itens = venda.Itens.Select(i => new
            {
                i.Id, i.ProdutoId, i.Descricao, i.Quantidade,
                i.PrecoUnitario, i.PercentualDesconto, i.TotalDesconto, i.Total
            }),
            pagamentos = venda.Pagamentos.Select(p => new
            {
                p.Id, forma = FormaLabel(p.Forma), p.Valor, p.Parcelas
            })
        });
    }

    private static string FormaLabel(Domain.Vendas.Entities.FormaPagamento f) => f switch
    {
        Domain.Vendas.Entities.FormaPagamento.CartaoCredito => "Crédito",
        Domain.Vendas.Entities.FormaPagamento.CartaoDebito => "Débito",
        Domain.Vendas.Entities.FormaPagamento.Crediario => "Crediário",
        _ => f.ToString()
    };
}

public record AdicionarItemRequest(Guid ProdutoId, decimal Quantidade, decimal? PrecoUnitario = null, decimal PercentualDesconto = 0, decimal? DescontoValor = null, decimal? TotalInformado = null);
public record FinalizarVendaRequest(IList<PagamentoDto> Pagamentos, string? CpfCnpjConsumidor = null,
    decimal CashbackUsado = 0,
    bool EhEntrega = false, decimal TaxaEntrega = 0,
    string? EntregaNome = null, string? EntregaTelefone = null, string? EntregaEndereco = null);
