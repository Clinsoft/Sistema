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
        var tarefas = (await Abastecimento(empresaId, ini, f, ct)).Where(t => t.Loja == localEstoqueId).ToList();
        return Ok(new
        {
            colaboradores,
            tarefas = tarefas.Select(t => new { inicioSemana = t.Inicio.ToString("yyyy-MM-dd"), tarefa = "Abastecimento", t.UsuarioId, t.Auto }),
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
        var tarefas = (await Abastecimento(empresaId, ini, f, ct)).Where(t => t.UsuarioId == uid).ToList();
        return Ok(new
        {
            dias = dias.Select(d => new { data = d.Data.ToString("yyyy-MM-dd"), d.Tipo, d.Horario, d.Observacao, d.loja }),
            tarefas = tarefas.Select(t => new { inicioSemana = t.Inicio.ToString("yyyy-MM-dd"), tarefa = "Abastecimento" })
        });
    }

    /// <summary>Responsável pelo abastecimento por (loja, semana): a escolhida pelo gestor ou, se não houver,
    /// quem mais ABRE a loja (entra às 8h) de segunda a sábado naquela semana.</summary>
    private async Task<List<(Guid Loja, DateTime Inicio, Guid UsuarioId, bool Auto)>> Abastecimento(
        Guid empresaId, DateTime ini, DateTime f, CancellationToken ct)
    {
        var de = ini.AddDays(-(int)ini.DayOfWeek);           // domingo da 1ª semana
        var ate = f.AddDays(6 - (int)f.DayOfWeek);           // sábado da última
        var explicitas = await db.EscalasTarefaSemana.AsNoTracking()
            .Where(t => t.EmpresaId == empresaId && t.Tarefa == "Abastecimento" && t.InicioSemana >= de && t.InicioSemana <= ate)
            .Select(t => new { t.LocalEstoqueId, t.InicioSemana, t.UsuarioId }).ToListAsync(ct);
        var dias = await db.EscalasDia.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.Data >= de && x.Data <= ate && x.Tipo == "Trabalho")
            .Select(x => new { x.LocalEstoqueId, x.UsuarioId, x.Data, x.Horario }).ToListAsync(ct);
        var auto = dias
            .Where(d => d.Data.DayOfWeek != DayOfWeek.Sunday && d.Horario != null
                && (d.Horario.StartsWith("8h") || d.Horario.StartsWith("08")) && d.Horario.Contains('/'))
            .GroupBy(d => (d.LocalEstoqueId, Inicio: d.Data.AddDays(-(int)d.Data.DayOfWeek)))
            .Select(g => (g.Key.LocalEstoqueId, g.Key.Inicio,
                g.GroupBy(x => x.UsuarioId).OrderByDescending(x => x.Count()).First().Key));
        var res = explicitas.Select(e => (e.LocalEstoqueId, e.InicioSemana, e.UsuarioId, false)).ToList();
        foreach (var a in auto)
            if (!res.Any(r => r.Item1 == a.Item1 && r.Item2 == a.Item2)) res.Add((a.Item1, a.Item2, a.Item3, true));
        return res;
    }

    /// <summary>Define (ou remove, se UsuarioId nulo) a responsável por uma tarefa da semana.</summary>
    [HttpPut("tarefa")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> SalvarTarefa([FromBody] TarefaSemanaRequest req, CancellationToken ct)
    {
        var ini = req.InicioSemana.Date;
        var t = await db.EscalasTarefaSemana.FirstOrDefaultAsync(x => x.EmpresaId == req.EmpresaId
            && x.LocalEstoqueId == req.LocalEstoqueId && x.InicioSemana == ini && x.Tarefa == req.Tarefa, ct);
        if (req.UsuarioId is null) { if (t is not null) db.EscalasTarefaSemana.Remove(t); }
        else if (t is null) db.EscalasTarefaSemana.Add(EscalaTarefaSemana.Criar(req.EmpresaId, req.LocalEstoqueId, ini, req.Tarefa, req.UsuarioId.Value));
        else t.Trocar(req.UsuarioId.Value);
        await db.SaveChangesAsync(ct);
        return NoContent();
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

public record TarefaSemanaRequest(Guid EmpresaId, Guid LocalEstoqueId, DateTime InicioSemana, string Tarefa, Guid? UsuarioId);
public record EscalaDiaRequest(Guid UsuarioId, DateTime Data, string? Tipo, string? Horario, string? Observacao);
public record SalvarEscalaRequest(Guid EmpresaId, Guid LocalEstoqueId, List<EscalaDiaRequest> Dias);
