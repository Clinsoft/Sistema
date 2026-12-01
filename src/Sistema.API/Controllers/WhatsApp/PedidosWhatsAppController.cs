using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Shared.Interfaces;
using Sistema.Domain.WhatsApp.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.WhatsApp;

/// <summary>
/// Pedidos recebidos pela loja (WhatsApp e VITRINE pública). A tela de Pedidos do
/// front consome estas rotas (antes apontavam para endpoints inexistentes).
/// </summary>
[ApiController]
[Route("api/whatsapp/pedidos")]
[Authorize]
[Sistema.API.Auth.RequerRecurso(Sistema.Domain.Assinaturas.Recurso.Whatsapp)]
public class PedidosWhatsAppController(SistemaDbContext db, IUnitOfWork uow) : ControllerBase
{
    private static readonly TimeZoneInfo TzBrasil =
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");

    /// <summary>Lista pedidos da loja (filtra por loja quando informado).</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId,
        [FromQuery] Guid? localEstoqueId, [FromQuery] string? status, CancellationToken ct)
    {
        var query = db.PedidosWhatsApp.AsNoTracking()
            .Include(p => p.Itens)
            .Where(p => p.EmpresaId == empresaId
                     && (localEstoqueId == null || p.LocalEstoqueId == localEstoqueId));

        if (!string.IsNullOrEmpty(status) && Enum.TryParse<StatusPedidoWhatsApp>(status, out var st))
            query = query.Where(p => p.Status == st);

        var pedidos = await query.OrderByDescending(p => p.CriadoEm).ToListAsync(ct);

        return Ok(pedidos.Select(p => new
        {
            p.Id,
            data = TimeZoneInfo.ConvertTimeFromUtc(p.CriadoEm, TzBrasil).ToString("dd/MM/yyyy HH:mm"),
            clienteNome = p.NomeCliente,
            clienteTelefone = p.TelefoneCliente,
            p.Total,
            status = p.Status.ToString(),
            tipoEntrega = p.TipoEntrega.ToString(),
            p.EnderecoEntrega,
            p.Observacao,
            itens = p.Itens.Select(i => new { i.Descricao, i.Quantidade, i.PrecoUnitario, i.Total }),
        }));
    }

    /// <summary>Dados do pedido para carregar no PDV como ENTREGA (conferir e finalizar):
    /// itens com produtoId/código/unidade + nome/telefone/endereço do cliente.</summary>
    [HttpGet("{id:guid}/para-pdv")]
    public async Task<IActionResult> ParaPdv(Guid id, CancellationToken ct)
    {
        var pedido = await db.PedidosWhatsApp.AsNoTracking().Include(p => p.Itens)
            .FirstOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return NotFound(new { mensagem = "Pedido não encontrado." });
        if (pedido.Status == StatusPedidoWhatsApp.Cancelado)
            return BadRequest(new { mensagem = "Pedido cancelado não pode ir para o PDV." });

        var prodIds = pedido.Itens.Select(i => i.ProdutoId).Distinct().ToList();
        var prods = await (
            from p in db.Produtos.AsNoTracking()
            where prodIds.Contains(p.Id)
            join u in db.UnidadesMedida.AsNoTracking() on p.UnidadeMedidaId equals u.Id into uj
            from u in uj.DefaultIfEmpty()
            select new { p.Id, p.Codigo, p.VendidoFracionado, p.ProdutoBalanca, Sigla = u != null ? u.Sigla : "UN" }
        ).ToDictionaryAsync(x => x.Id, ct);

        return Ok(new
        {
            pedido.Id,
            pedido.NomeCliente,
            pedido.TelefoneCliente,
            pedido.EnderecoEntrega,
            tipoEntrega = pedido.TipoEntrega.ToString(),
            pedido.LocalEstoqueId,
            pedido.ClienteId,
            itens = pedido.Itens.Select(i =>
            {
                var pr = prods.GetValueOrDefault(i.ProdutoId);
                return new
                {
                    produtoId = i.ProdutoId,
                    descricao = i.Descricao,
                    quantidade = i.Quantidade,
                    precoUnitario = i.PrecoUnitario,
                    codigo = pr?.Codigo ?? "",
                    unidade = pr?.Sigla ?? "UN",
                    porPeso = pr != null && (pr.VendidoFracionado || pr.ProdutoBalanca),
                };
            }),
        });
    }

    /// <summary>Avança/atualiza o status do pedido (Novo → EmSeparacao → Enviado → Entregue).</summary>
    [HttpPatch("{id:guid}/status")]
    public async Task<IActionResult> AtualizarStatus(Guid id,
        [FromBody] AtualizarStatusPedidoRequest req, CancellationToken ct)
    {
        if (!Enum.TryParse<StatusPedidoWhatsApp>(req.Status, out var novo))
            return BadRequest(new { mensagem = "Status inválido." });

        var pedido = await db.PedidosWhatsApp.FirstOrDefaultAsync(p => p.Id == id, ct);
        if (pedido is null) return NotFound(new { mensagem = "Pedido não encontrado." });

        pedido.AvancarStatus(novo);
        await uow.SalvarAsync(ct);
        return Ok(new { pedido.Id, status = pedido.Status.ToString() });
    }
}

public record AtualizarStatusPedidoRequest(string Status);
