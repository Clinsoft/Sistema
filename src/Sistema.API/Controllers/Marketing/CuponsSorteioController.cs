using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Marketing.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Marketing;

[ApiController]
[Route("api/cupons-sorteio")]
[Authorize]
[Sistema.API.Auth.RequerRecurso(Sistema.Domain.Assinaturas.Recurso.Fidelidade)]
public class CuponsSorteioController(SistemaDbContext db) : ControllerBase
{
    /// <summary>
    /// Gera os números da sorte de uma venda. A quantidade sai do total gravado da venda (não do que o
    /// caixa informa) e chamar de novo para a mesma venda devolve os números já gerados.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Gerar([FromBody] GerarCupomRequest req, CancellationToken ct)
    {
        var promo = await db.Promocoes.AsNoTracking()
            .FirstOrDefaultAsync(p => p.Id == req.PromocaoId && p.EmpresaId == req.EmpresaId && p.Tipo == "Sorteio", ct)
            ?? throw new KeyNotFoundException("Sorteio não encontrado.");
        var venda = await db.Vendas.AsNoTracking()
            .Where(v => v.Id == req.VendaId && v.EmpresaId == req.EmpresaId)
            .Select(v => new { v.Id, v.Status, v.Total, v.DataHora, v.LocalEstoqueId })
            .FirstOrDefaultAsync(ct)
            ?? throw new KeyNotFoundException("Venda não encontrada.");

        if (venda.Status != StatusVenda.Finalizada)
            return BadRequest(new { mensagem = "Só venda finalizada participa do sorteio." });
        if (promo.LocalEstoqueId is not null && promo.LocalEstoqueId != venda.LocalEstoqueId)
            return BadRequest(new { mensagem = "Este sorteio é de outra loja." });
        if (venda.DataHora.Date < promo.DataInicio.Date
            || (promo.DataFim.HasValue && venda.DataHora.Date > promo.DataFim.Value.Date))
            return BadRequest(new { mensagem = "A compra está fora do período do sorteio." });

        var quantidade = promo.NumerosDaSorte(venda.Total);
        if (quantidade == 0)
            return BadRequest(new { mensagem = "A compra não atingiu o valor mínimo do sorteio." });

        List<int> numeros = [];
        // Serializable: dois caixas ao mesmo tempo não podem tirar o mesmo número.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(System.Data.IsolationLevel.Serializable, ct);

            numeros = await db.CuponsSorteio.AsNoTracking()
                .Where(c => c.PromocaoId == promo.Id && c.VendaId == venda.Id)
                .OrderBy(c => c.Numero).Select(c => c.Numero).ToListAsync(ct);
            if (numeros.Count > 0) return;

            var ultimo = await db.CuponsSorteio.AsNoTracking()
                .Where(c => c.PromocaoId == promo.Id)
                .MaxAsync(c => (int?)c.Numero, ct) ?? 0;
            numeros = Enumerable.Range(ultimo + 1, quantidade).ToList();
            foreach (var n in numeros)
                db.CuponsSorteio.Add(CupomSorteio.Criar(req.EmpresaId, promo.Id, venda.LocalEstoqueId,
                    n, req.ClienteId, req.NomeCliente, req.Telefone, venda.Id, venda.Total));
            await db.SaveChangesAsync(ct);
            await tx.CommitAsync(ct);
        });

        return Ok(new { numero = numeros[0], numeros, premio = promo.Nome, textoCupom = promo.TextoCupom });
    }

    // Números de venda cancelada depois não concorrem.
    private IQueryable<CupomSorteio> CuponsValidos(Guid empresaId, Guid promocaoId)
        => db.CuponsSorteio.Where(c => c.EmpresaId == empresaId && c.PromocaoId == promocaoId
            && !db.Vendas.Any(v => v.Id == c.VendaId && v.Status == StatusVenda.Cancelada));

    /// <summary>Lista os cupons de uma promoção (para conferência/exportação).</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, [FromQuery] Guid promocaoId,
        CancellationToken ct)
    {
        var cupons = await CuponsValidos(empresaId, promocaoId).AsNoTracking()
            .OrderBy(c => c.Numero)
            .Select(c => new { c.Id, c.Numero, c.NomeCliente, c.Telefone, c.ValorCompra, c.CriadoEm, c.Sorteado })
            .ToListAsync(ct);
        return Ok(cupons);
    }

    /// <summary>Sorteia um cupom aleatório (opcionalmente entre os ainda não sorteados) e o marca.</summary>
    [HttpPost("sortear")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> Sortear([FromBody] SortearRequest req, CancellationToken ct)
    {
        var q = CuponsValidos(req.EmpresaId, req.PromocaoId);
        if (req.ApenasNaoSorteados) q = q.Where(c => !c.Sorteado
            // Quem já foi sorteado (ganhou ou foi desclassificado) não volta com outro número.
            && !db.CuponsSorteio.Any(s => s.PromocaoId == c.PromocaoId && s.Sorteado
                && s.ClienteId != null && s.ClienteId == c.ClienteId));

        var total = await q.CountAsync(ct);
        if (total == 0) return BadRequest(new { mensagem = "Nenhum cupom disponível para sorteio." });

        var skip = Random.Shared.Next(total);
        var cupom = await q.OrderBy(c => c.Numero).Skip(skip).FirstAsync(ct);
        cupom.MarcarSorteado();
        await db.SaveChangesAsync(ct);

        return Ok(new { cupom.Id, cupom.Numero, cupom.NomeCliente, cupom.Telefone, cupom.ValorCompra });
    }
}

public record GerarCupomRequest(
    Guid EmpresaId, Guid PromocaoId, Guid? LocalEstoqueId,
    Guid? ClienteId, string NomeCliente, string? Telefone,
    Guid? VendaId, decimal ValorCompra);

public record SortearRequest(Guid EmpresaId, Guid PromocaoId, bool ApenasNaoSorteados = true);
