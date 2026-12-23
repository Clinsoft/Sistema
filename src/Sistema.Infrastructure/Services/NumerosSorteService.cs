using System.Data;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Marketing.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.Infrastructure.Services;

public record NumerosGerados(Guid PromocaoId, string Premio, string? TextoCupom,
    string Nome, string? Telefone, List<int> Numeros);

/// <summary>Geração dos números da sorte (promoção do tipo "Sorteio") de uma venda.</summary>
public static class NumerosSorteService
{
    /// <summary>
    /// Gera sozinho os números de uma venda finalizada, em todos os sorteios vigentes da loja.
    /// Precisa saber quem comprou: cliente da venda ou, na entrega, nome + telefone informados.
    /// Sem isso devolve vazio e o caixa pede os dados.
    /// </summary>
    public static async Task<List<NumerosGerados>> GerarAutomaticoAsync(SistemaDbContext db, Guid vendaId)
    {
        var venda = await db.Vendas.AsNoTracking().FirstOrDefaultAsync(v => v.Id == vendaId);
        if (venda is null || venda.Status != StatusVenda.Finalizada) return [];

        var dia = venda.DataHora.Date;
        var promos = await db.Promocoes.AsNoTracking()
            .Where(p => p.EmpresaId == venda.EmpresaId && p.Tipo == "Sorteio" && p.Ativa
                && (p.LocalEstoqueId == null || p.LocalEstoqueId == venda.LocalEstoqueId)
                && p.DataInicio <= dia && (p.DataFim == null || p.DataFim >= dia)
                && p.ValorMinimoPedido <= venda.Total)
            .ToListAsync();
        if (promos.Count == 0) return [];

        string? nome = null, telefone = null;
        if (venda.ClienteId is not null)
        {
            var c = await db.Clientes.AsNoTracking().Where(x => x.Id == venda.ClienteId)
                .Select(x => new { x.Nome, x.Celular, x.Telefone }).FirstOrDefaultAsync();
            nome = c?.Nome;
            telefone = string.IsNullOrWhiteSpace(c?.Celular) ? c?.Telefone : c.Celular;
        }
        if (string.IsNullOrWhiteSpace(telefone)) telefone = venda.EntregaTelefone;
        if (string.IsNullOrWhiteSpace(nome) && !string.IsNullOrWhiteSpace(telefone)) nome = venda.EntregaNome;
        if (string.IsNullOrWhiteSpace(nome)) return [];

        var gerados = new List<NumerosGerados>();
        foreach (var promo in promos)
        {
            var numeros = await GerarAsync(db, promo, venda.Id, venda.Total, venda.LocalEstoqueId,
                venda.ClienteId, nome, telefone);
            if (numeros.Count > 0)
                gerados.Add(new(promo.Id, promo.Nome, promo.TextoCupom, nome, telefone, numeros));
        }
        return gerados;
    }

    /// <summary>Grava os números da venda no sorteio. Chamar de novo devolve os já gerados.</summary>
    public static async Task<List<int>> GerarAsync(SistemaDbContext db, Promocao promo, Guid vendaId,
        decimal total, Guid? localEstoqueId, Guid? clienteId, string nome, string? telefone)
    {
        var quantidade = promo.NumerosDaSorte(total);
        if (quantidade == 0) return [];
        nome = Cortar(nome.Trim(), 150)!;
        telefone = Cortar(telefone?.Trim(), 20);

        List<int> numeros = [];
        // Serializable: dois caixas ao mesmo tempo não podem tirar o mesmo número.
        await db.Database.CreateExecutionStrategy().ExecuteAsync(async () =>
        {
            db.ChangeTracker.Clear();
            await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

            numeros = await db.CuponsSorteio.AsNoTracking()
                .Where(c => c.PromocaoId == promo.Id && c.VendaId == vendaId)
                .OrderBy(c => c.Numero).Select(c => c.Numero).ToListAsync();
            if (numeros.Count > 0) return;

            var ultimo = await db.CuponsSorteio.AsNoTracking()
                .Where(c => c.PromocaoId == promo.Id)
                .MaxAsync(c => (int?)c.Numero) ?? 0;
            numeros = Enumerable.Range(ultimo + 1, quantidade).ToList();
            foreach (var n in numeros)
                db.CuponsSorteio.Add(CupomSorteio.Criar(promo.EmpresaId, promo.Id, localEstoqueId,
                    n, clienteId, nome, telefone, vendaId, total));
            await db.SaveChangesAsync();
            await tx.CommitAsync();
        });
        return numeros;
    }

    private static string? Cortar(string? s, int max) => s is { } t && t.Length > max ? t[..max] : s;
}
