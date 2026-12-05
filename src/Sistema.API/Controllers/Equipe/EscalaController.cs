using System.Security.Claims;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Escala de trabalho (5x2 etc.) por loja e colaborador. Todos veem; gestor edita.</summary>
[ApiController]
[Route("api/escala")]
[Authorize]
public class EscalaController(SistemaDbContext db) : ControllerBase
{
    private static readonly HashSet<string> Tipos = ["Trabalho", "Folga", "Feriado"];

    private Guid UsuarioId =>
        Guid.TryParse(User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    /// <summary>Escala da loja no período: colaboradores (da loja + quem tem dia lançado) e os dias.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, [FromQuery] Guid localEstoqueId,
        [FromQuery] DateTime inicio, [FromQuery] DateTime fim, CancellationToken ct)
    {
        var ini = inicio.Date; var f = fim.Date;
        var dias = await db.EscalasDia.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.LocalEstoqueId == localEstoqueId && x.Data >= ini && x.Data <= f)
            .Select(x => new { x.UsuarioId, data = x.Data, x.Tipo, x.Horario, x.Observacao })
            .ToListAsync(ct);
        var idsComDia = dias.Select(d => d.UsuarioId).Distinct().ToList();
        var colaboradores = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId &&
                ((u.Ativo && u.LocalEstoqueId == localEstoqueId) || idsComDia.Contains(u.Id)))
            .OrderBy(u => u.Nome)
            .Select(u => new { u.Id, u.Nome, u.Cargo })
            .ToListAsync(ct);
        return Ok(new
        {
            colaboradores,
            dias = dias.Select(d => new { d.UsuarioId, data = d.data.ToString("yyyy-MM-dd"), d.Tipo, d.Horario, d.Observacao })
        });
    }

    /// <summary>Minha escala (do usuário logado), em qualquer loja.</summary>
    [HttpGet("minha")]
    public async Task<IActionResult> Minha([FromQuery] Guid empresaId,
        [FromQuery] DateTime inicio, [FromQuery] DateTime fim, CancellationToken ct)
    {
        var uid = UsuarioId;
        var ini = inicio.Date; var f = fim.Date;
        var dias = await (from e in db.EscalasDia.AsNoTracking()
                          join l in db.LocaisEstoque.AsNoTracking() on e.LocalEstoqueId equals l.Id
                          where e.EmpresaId == empresaId && e.UsuarioId == uid && e.Data >= ini && e.Data <= f
                          orderby e.Data
                          select new { e.Data, e.Tipo, e.Horario, e.Observacao, loja = l.Nome })
            .ToListAsync(ct);
        return Ok(dias.Select(d => new { data = d.Data.ToString("yyyy-MM-dd"), d.Tipo, d.Horario, d.Observacao, d.loja }));
    }

    /// <summary>Grava (upsert) vários dias. Tipo vazio/nulo = apaga o dia.</summary>
    [HttpPut]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> Salvar([FromBody] SalvarEscalaRequest req, CancellationToken ct)
    {
        if (req.Dias is null || req.Dias.Count == 0) return Ok(new { salvos = 0 });
        foreach (var d in req.Dias)
            if (!string.IsNullOrWhiteSpace(d.Tipo) && !Tipos.Contains(d.Tipo))
                return BadRequest(new { mensagem = $"Tipo inválido: {d.Tipo}" });

        var usuarios = req.Dias.Select(d => d.UsuarioId).Distinct().ToList();
        var datas = req.Dias.Select(d => d.Data.Date).ToList();
        var min = datas.Min(); var max = datas.Max();
        var existentes = await db.EscalasDia
            .Where(x => x.EmpresaId == req.EmpresaId && usuarios.Contains(x.UsuarioId) && x.Data >= min && x.Data <= max)
            .ToListAsync(ct);

        var salvos = 0;
        foreach (var d in req.Dias)
        {
            var data = d.Data.Date;
            var e = existentes.FirstOrDefault(x => x.UsuarioId == d.UsuarioId && x.Data == data);
            var horario = string.IsNullOrWhiteSpace(d.Horario) ? null : d.Horario.Trim();
            var obs = string.IsNullOrWhiteSpace(d.Observacao) ? null : d.Observacao.Trim();
            if (string.IsNullOrWhiteSpace(d.Tipo))
            {
                if (e is not null) { db.EscalasDia.Remove(e); salvos++; }
                continue;
            }
            if (e is null)
            {
                e = EscalaDia.Criar(req.EmpresaId, req.LocalEstoqueId, d.UsuarioId, data, d.Tipo, horario, obs);
                db.EscalasDia.Add(e);
                existentes.Add(e);
            }
            else e.Atualizar(req.LocalEstoqueId, d.Tipo, horario, obs);
            salvos++;
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { salvos });
    }
}

public record EscalaDiaRequest(Guid UsuarioId, DateTime Data, string? Tipo, string? Horario, string? Observacao);
public record SalvarEscalaRequest(Guid EmpresaId, Guid LocalEstoqueId, List<EscalaDiaRequest> Dias);
