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
public class EscalaController(SistemaDbContext db, IWebHostEnvironment env,
    Sistema.Infrastructure.Jobs.ArquivarDemonstrativosJob premiacao) : ControllerBase
{
    private static readonly HashSet<string> Tipos = ["Trabalho", "Folga", "Feriado", "Falta", "Atestado", "Ferias"];

    private Guid UsuarioId =>
        Guid.TryParse(User.FindFirst("sub")?.Value
            ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;

    /// <summary>Convenção coletiva: não pode trabalhar dois domingos seguidos. Avisa os pares que tocam o período.</summary>
    private async Task<List<string>> DomingosSeguidos(Guid empresaId, List<Guid> usuarios, DateTime ini, DateTime fim, CancellationToken ct)
    {
        var de = ini.Date.AddDays(-7); var ate = fim.Date.AddDays(7);
        var trab = (await (from e in db.EscalasDia.AsNoTracking()
                           join u in db.Usuarios.AsNoTracking() on e.UsuarioId equals u.Id
                           where e.EmpresaId == empresaId && usuarios.Contains(e.UsuarioId) && e.Tipo == "Trabalho" && e.Data >= de && e.Data <= ate
                           select new { e.UsuarioId, u.Nome, e.Data }).ToListAsync(ct))
            .Where(e => e.Data.DayOfWeek == DayOfWeek.Sunday).ToList();
        var chaves = trab.Select(t => (t.UsuarioId, t.Data.Date)).ToHashSet();
        return trab.Where(t => chaves.Contains((t.UsuarioId, t.Data.Date.AddDays(7)))
                && (t.Data.Date >= ini.Date || t.Data.Date.AddDays(7) <= fim.Date))
            .OrderBy(t => t.Data).ThenBy(t => t.Nome)
            .Select(t => $"{t.Nome} está em dois domingos seguidos: {t.Data:dd/MM} e {t.Data.AddDays(7):dd/MM}. A convenção não permite.").Distinct().ToList();
    }

    /// <summary>Escala da loja no período: colaboradores (da loja + quem tem dia lançado) e os dias.</summary>
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, [FromQuery] Guid localEstoqueId,
        [FromQuery] DateTime inicio, [FromQuery] DateTime fim, CancellationToken ct)
    {
        var ini = inicio.Date; var f = fim.Date;
        var dias = await db.EscalasDia.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.LocalEstoqueId == localEstoqueId && x.Data >= ini && x.Data <= f)
            .Select(x => new { x.UsuarioId, data = x.Data, x.Tipo, x.Horario, x.Observacao, atestadoNome = x.AtestadoNome })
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
            domingosSeguidos = await DomingosSeguidos(empresaId, colaboradores.Select(c => c.Id).ToList(), ini, f, ct),
            tarefas = tarefas.Select(t => new { inicioSemana = t.Inicio.ToString("yyyy-MM-dd"), tarefa = "Abastecimento", t.UsuarioId, t.Auto }),
            dias = dias.Select(d => new { d.UsuarioId, data = d.data.ToString("yyyy-MM-dd"), d.Tipo, d.Horario, d.Observacao, d.atestadoNome })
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
            tarefas = tarefas.Select(t => new { inicioSemana = t.Inicio.ToString("yyyy-MM-dd"), tarefa = "Abastecimento", localEstoqueId = t.Loja })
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

    /// <summary>Marcações do checklist da loja num período (por dia), com quem marcou.</summary>
    [HttpGet("checklist")]
    public async Task<IActionResult> ListarChecklist([FromQuery] Guid empresaId, [FromQuery] Guid localEstoqueId,
        [FromQuery] DateTime inicio, [FromQuery] DateTime fim, [FromQuery] string tarefa = "Abastecimento", CancellationToken ct = default)
    {
        var ini = inicio.Date; var f = fim.Date;
        var lista = await (from c in db.ChecklistsDia.AsNoTracking()
                           join u in db.Usuarios.AsNoTracking() on c.UsuarioId equals u.Id into uj
                           from u in uj.DefaultIfEmpty()
                           where c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId && c.Tarefa == tarefa
                               && c.Data >= ini && c.Data <= f
                           select new { c.Data, c.Itens, usuario = u != null ? u.Nome : null, quando = c.AtualizadoEm ?? c.CriadoEm })
            .ToListAsync(ct);
        return Ok(lista.Select(c => new
        {
            data = c.Data.ToString("yyyy-MM-dd"),
            itens = System.Text.Json.JsonSerializer.Deserialize<List<string>>(c.Itens) ?? [],
            c.usuario, quando = DateTime.SpecifyKind(c.quando, DateTimeKind.Utc)
        }));
    }

    /// <summary>Grava as marcações do checklist do dia. Colaborador só marca o dia de hoje; gestor qualquer dia.</summary>
    [HttpPut("checklist")]
    public async Task<IActionResult> SalvarChecklist([FromBody] ChecklistRequest req, CancellationToken ct)
    {
        var data = req.Data.Date;
        var gestor = User.IsInRole("Administrador") || User.IsInRole("Gerente");
        var hojeBrt = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Brt).Date;
        if (!gestor && data != hojeBrt) return BadRequest(new { mensagem = "Só dá para marcar o checklist de hoje." });
        var tarefa = string.IsNullOrWhiteSpace(req.Tarefa) ? "Abastecimento" : req.Tarefa;
        var c = await db.ChecklistsDia.FirstOrDefaultAsync(x => x.EmpresaId == req.EmpresaId
            && x.LocalEstoqueId == req.LocalEstoqueId && x.Data == data && x.Tarefa == tarefa, ct);
        if (c is null) { c = ChecklistDia.Criar(req.EmpresaId, req.LocalEstoqueId, data, tarefa); db.ChecklistsDia.Add(c); }
        c.Marcar(System.Text.Json.JsonSerializer.Serialize(req.Itens ?? []), UsuarioId);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    private static readonly TimeZoneInfo Brt = ResolverBrt();
    private static TimeZoneInfo ResolverBrt()
    {
        foreach (var id in new[] { "America/Sao_Paulo", "E. South America Standard Time" })
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT");
    }

    // ── Aceite (ciência) da escala do mês ──────────────────────────────────
    private static readonly string[] Meses = ["", "janeiro", "fevereiro", "março", "abril", "maio", "junho",
        "julho", "agosto", "setembro", "outubro", "novembro", "dezembro"];
    private static readonly string[] Sem = ["Dom", "Seg", "Ter", "Qua", "Qui", "Sex", "Sáb"];

    /// <summary>Texto da escala do colaborador no mês (o que ele vê e aceita) + hash dessa versão.</summary>
    private async Task<(string Resumo, string Hash, int Dias)> ResumoMes(Guid empresaId, Guid uid, int ano, int mes, CancellationToken ct)
    {
        var ini = new DateTime(ano, mes, 1); var fim = ini.AddMonths(1).AddDays(-1);
        var dias = await (from e in db.EscalasDia.AsNoTracking()
                          join l in db.LocaisEstoque.AsNoTracking() on e.LocalEstoqueId equals l.Id
                          where e.EmpresaId == empresaId && e.UsuarioId == uid && e.Data >= ini && e.Data <= fim
                          orderby e.Data
                          select new { e.Data, e.Tipo, e.Horario, e.Observacao, loja = l.Nome }).ToListAsync(ct);
        var linhas = dias.Select(d => $"{Sem[(int)d.Data.DayOfWeek]} {d.Data:dd/MM} — " +
            (d.Tipo == "Trabalho" ? d.Horario ?? "Trabalho" : d.Tipo == "Ferias" ? "Férias" : d.Tipo) +
            (string.IsNullOrWhiteSpace(d.Observacao) ? "" : $" ({d.Observacao})") + $" · {d.loja}");
        var resumo = string.Join("\n", linhas);
        var hash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(System.Text.Encoding.UTF8.GetBytes(resumo)))[..32];
        return (resumo, hash, dias.Count);
    }

    /// <summary>Escalas (mês atual e próximo) que o usuário logado ainda não aceitou na versão atual.</summary>
    [HttpGet("aceite/pendentes")]
    public async Task<IActionResult> AceitesPendentes([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var uid = UsuarioId;
        var hoje = TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Brt).Date;
        var pend = new List<object>();
        foreach (var d in new[] { hoje, hoje.AddMonths(1) })
        {
            var (resumo, hash, n) = await ResumoMes(empresaId, uid, d.Year, d.Month, ct);
            if (n == 0) continue;
            var ok = await db.EscalaAceites.AnyAsync(a => a.EmpresaId == empresaId && a.UsuarioId == uid
                && a.Ano == d.Year && a.Mes == d.Month && a.Hash == hash, ct);
            if (ok) continue;
            var antes = await db.EscalaAceites.AnyAsync(a => a.EmpresaId == empresaId && a.UsuarioId == uid
                && a.Ano == d.Year && a.Mes == d.Month, ct);
            pend.Add(new { ano = d.Year, mes = d.Month, nomeMes = $"{Meses[d.Month]}/{d.Year}", hash, linhas = resumo.Split('\n'), alterada = antes });
        }
        return Ok(pend);
    }

    /// <summary>Registra o aceite da escala (com data/hora, IP e navegador).</summary>
    [HttpPost("aceite")]
    public async Task<IActionResult> Aceitar([FromBody] AceiteEscalaRequest req, CancellationToken ct)
    {
        var uid = UsuarioId;
        var (resumo, hash, n) = await ResumoMes(req.EmpresaId, uid, req.Ano, req.Mes, ct);
        if (n == 0) return BadRequest(new { mensagem = "Não há escala para este mês." });
        if (hash != req.Hash) return Conflict(new { mensagem = "A escala foi alterada enquanto você lia. Confira de novo." });
        var ip = Request.Headers["X-Forwarded-For"].FirstOrDefault()?.Split(',')[0].Trim()
            ?? HttpContext.Connection.RemoteIpAddress?.ToString();
        var ua = Request.Headers.UserAgent.ToString();
        db.EscalaAceites.Add(EscalaAceite.Criar(req.EmpresaId, uid, req.Ano, req.Mes, hash, resumo, ip,
            ua.Length > 300 ? ua[..300] : ua));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Situação dos aceites da loja no mês (para o gestor).</summary>
    [HttpGet("aceite")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> SituacaoAceites([FromQuery] Guid empresaId, [FromQuery] Guid localEstoqueId,
        [FromQuery] int ano, [FromQuery] int mes, CancellationToken ct)
    {
        var ini = new DateTime(ano, mes, 1); var fim = ini.AddMonths(1).AddDays(-1);
        var uids = await db.EscalasDia.AsNoTracking()
            .Where(e => e.EmpresaId == empresaId && e.LocalEstoqueId == localEstoqueId && e.Data >= ini && e.Data <= fim)
            .Select(e => e.UsuarioId).Distinct().ToListAsync(ct);
        var res = new List<object>();
        foreach (var u in uids)
        {
            var (_, hash, _) = await ResumoMes(empresaId, u, ano, mes, ct);
            var ult = await db.EscalaAceites.AsNoTracking()
                .Where(a => a.EmpresaId == empresaId && a.UsuarioId == u && a.Ano == ano && a.Mes == mes)
                .OrderByDescending(a => a.CriadoEm).FirstOrDefaultAsync(ct);
            res.Add(new
            {
                usuarioId = u,
                situacao = ult is null ? "Pendente" : ult.Hash == hash ? "Aceito" : "Alterada",
                aceitoEm = ult is null ? (DateTime?)null : DateTime.SpecifyKind(ult.CriadoEm, DateTimeKind.Utc),
                ip = ult?.Ip
            });
        }
        return Ok(res);
    }

    /// <summary>Gera (ou refaz) a escala da loja no período, continuando o rodízio dos dias anteriores.
    /// Use ao trocar de colaboradora: refaz só dali para frente.</summary>
    [HttpPost("gerar")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> Gerar([FromBody] GerarEscalaRequest req,
        [FromServices] Sistema.Infrastructure.Equipe.GeradorEscalaService gerador, CancellationToken ct)
    {
        try
        {
            var r = await gerador.GerarAsync(req.EmpresaId, req.LocalEstoqueId, req.Inicio, req.Fim, ct);
            return Ok(new { r.Dias, r.Semanas, r.Avisos });
        }
        catch (InvalidOperationException ex) { return BadRequest(new { mensagem = ex.Message }); }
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
        var faltasAlteradas = new List<(Guid, DateTime)>();
        foreach (var d in req.Dias)
        {
            var data = d.Data.Date;
            var e = existentes.FirstOrDefault(x => x.UsuarioId == d.UsuarioId && x.Data == data);
            if ((e?.Tipo == "Falta") != (d.Tipo == "Falta")) faltasAlteradas.Add((d.UsuarioId, data));
            var horario = string.IsNullOrWhiteSpace(d.Horario) ? null : d.Horario.Trim();
            var obs = string.IsNullOrWhiteSpace(d.Observacao) ? null : d.Observacao.Trim();
            if (string.IsNullOrWhiteSpace(d.Tipo))
            {
                if (e is not null) { if (e.AtestadoArquivo is not null) ApagarArquivo(e.AtestadoArquivo); db.EscalasDia.Remove(e); salvos++; }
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
        await premiacao.FaltaAlteradaAsync(req.EmpresaId, faltasAlteradas);
        // só confere quando algum domingo mudou para trabalho
        var domingos = req.Dias.Where(d => d.Tipo == "Trabalho" && d.Data.DayOfWeek == DayOfWeek.Sunday).ToList();
        List<string> avisos = domingos.Count == 0 ? []
            : await DomingosSeguidos(req.EmpresaId, domingos.Select(d => d.UsuarioId).Distinct().ToList(), domingos.Min(d => d.Data), domingos.Max(d => d.Data), ct);
        return Ok(new { salvos, avisos });
    }

    /// <summary>Faltas e atestados no período (RH). localEstoqueId opcional = todas as lojas.</summary>
    [HttpGet("ocorrencias")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> Ocorrencias([FromQuery] Guid empresaId, [FromQuery] DateTime inicio,
        [FromQuery] DateTime fim, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var ini = inicio.Date; var f = fim.Date;
        var q = from e in db.EscalasDia.AsNoTracking()
                join u in db.Usuarios.AsNoTracking() on e.UsuarioId equals u.Id
                join l in db.LocaisEstoque.AsNoTracking() on e.LocalEstoqueId equals l.Id
                where e.EmpresaId == empresaId && e.Data >= ini && e.Data <= f
                      && (e.Tipo == "Falta" || e.Tipo == "Atestado")
                      && (localEstoqueId == null || e.LocalEstoqueId == localEstoqueId)
                orderby e.Data descending, u.Nome
                select new { e.UsuarioId, nome = u.Nome, e.LocalEstoqueId, loja = l.Nome, e.Data, e.Tipo, e.Observacao, e.AtestadoNome, e.AtestadoPrazo };
        var lista = await q.ToListAsync(ct);
        return Ok(lista.Select(x => new { x.UsuarioId, x.nome, x.LocalEstoqueId, x.loja, data = x.Data.ToString("yyyy-MM-dd"),
            x.Tipo, x.Observacao, x.AtestadoNome, atestadoPrazo = x.AtestadoPrazo }));
    }

    // ── Atestado (falta médica) ────────────────────────────────────────────
    private static readonly Dictionary<string, string> MimesAtestado = new(StringComparer.OrdinalIgnoreCase)
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
        [".heic"] = "image/heic", [".pdf"] = "application/pdf",
    };

    private string PastaAtestados()
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "atestados");
        Directory.CreateDirectory(p);
        return p;
    }

    private void ApagarArquivo(string arquivo)
    {
        try { var c = Path.Combine(PastaAtestados(), arquivo); if (System.IO.File.Exists(c)) System.IO.File.Delete(c); } catch { /* ignora */ }
    }

    /// <summary>Anexa (ou troca) o atestado de um dia marcado como Atestado.</summary>
    [HttpPost("atestado")]
    [Authorize(Roles = "Administrador,Gerente")]
    [RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> AnexarAtestado([FromForm] Guid empresaId, [FromForm] Guid usuarioId,
        [FromForm] DateTime data, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Selecione o arquivo do atestado." });
        if (arquivo.Length > 12_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 12 MB)." });
        var e = await db.EscalasDia.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId && x.Data == data.Date, ct);
        if (e is null || e.Tipo != "Atestado") return BadRequest(new { mensagem = "Marque o dia como Atestado antes de anexar." });
        return await GravarAtestado(e, arquivo, ct);
    }

    private async Task<IActionResult> GravarAtestado(EscalaDia e, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Selecione o arquivo do atestado." });
        if (arquivo.Length > 12_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 12 MB)." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (!MimesAtestado.TryGetValue(ext, out var mime)) return BadRequest(new { mensagem = "Envie foto (JPG/PNG/HEIC) ou PDF." });
        var nome = $"{e.Id:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(PastaAtestados(), nome)))
            await arquivo.CopyToAsync(fs, ct);
        if (e.AtestadoArquivo is not null) ApagarArquivo(e.AtestadoArquivo);
        var orig = Path.GetFileName(arquivo.FileName);
        if (orig.Length > 190) orig = orig[^190..];
        e.AnexarAtestado(nome, orig, mime);
        await db.SaveChangesAsync(ct);
        return Ok(new { atestadoNome = orig });
    }

    /// <summary>Baixa o atestado (gestor ou a própria colaboradora).</summary>
    [HttpGet("atestado")]
    public async Task<IActionResult> BaixarAtestado([FromQuery] Guid empresaId, [FromQuery] Guid usuarioId,
        [FromQuery] DateTime data, CancellationToken ct)
    {
        if (usuarioId != UsuarioId && !(User.IsInRole("Administrador") || User.IsInRole("Gerente"))) return Forbid();
        var e = await db.EscalasDia.AsNoTracking().FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId && x.Data == data.Date, ct);
        if (e?.AtestadoArquivo is null) return NotFound();
        var c = Path.Combine(PastaAtestados(), e.AtestadoArquivo);
        if (!System.IO.File.Exists(c)) return NotFound();
        return PhysicalFile(c, e.AtestadoContentType ?? "application/octet-stream", e.AtestadoNome, enableRangeProcessing: false);
    }

    /// <summary>Atestados que a própria colaboradora precisa enviar (marcados pelo RH, sem anexo, dentro do prazo).</summary>
    [HttpGet("meus-atestados-pendentes")]
    public async Task<IActionResult> MeusAtestadosPendentes([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var uid = UsuarioId; var agora = DateTime.UtcNow;
        var l = await (from e in db.EscalasDia.AsNoTracking()
                       join lj in db.LocaisEstoque.AsNoTracking() on e.LocalEstoqueId equals lj.Id
                       where e.EmpresaId == empresaId && e.UsuarioId == uid && e.Tipo == "Atestado"
                             && e.AtestadoArquivo == null && e.AtestadoPrazo != null && e.AtestadoPrazo > agora
                       orderby e.Data
                       select new { e.Data, e.AtestadoPrazo, loja = lj.Nome }).ToListAsync(ct);
        return Ok(l.Select(x => new { data = x.Data.ToString("yyyy-MM-dd"), prazo = DateTime.SpecifyKind(x.AtestadoPrazo!.Value, DateTimeKind.Utc), x.loja }));
    }

    /// <summary>A colaboradora envia o próprio atestado (só para dia marcado como Atestado pelo RH, dentro do prazo).</summary>
    [HttpPost("meu-atestado")]
    [RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> EnviarMeuAtestado([FromForm] Guid empresaId, [FromForm] DateTime data, IFormFile? arquivo, CancellationToken ct)
    {
        var uid = UsuarioId;
        var e = await db.EscalasDia.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == uid && x.Data == data.Date, ct);
        if (e is null || e.Tipo != "Atestado") return BadRequest(new { mensagem = "Esse dia não está marcado como atestado." });
        if (e.AtestadoArquivo is null && e.AtestadoPrazo is not null && e.AtestadoPrazo < DateTime.UtcNow)
            return BadRequest(new { mensagem = "O prazo de 48h para enviar o atestado venceu. Fale com a gestão." });
        return await GravarAtestado(e, arquivo, ct);
    }

    [HttpDelete("atestado")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> RemoverAtestado([FromQuery] Guid empresaId, [FromQuery] Guid usuarioId,
        [FromQuery] DateTime data, CancellationToken ct)
    {
        var e = await db.EscalasDia.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId && x.Data == data.Date, ct);
        if (e?.AtestadoArquivo is null) return NoContent();
        ApagarArquivo(e.AtestadoArquivo);
        e.RemoverAtestado();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}

public record GerarEscalaRequest(Guid EmpresaId, Guid LocalEstoqueId, DateTime Inicio, DateTime Fim);
public record AceiteEscalaRequest(Guid EmpresaId, int Ano, int Mes, string Hash);
public record ChecklistRequest(Guid EmpresaId, Guid LocalEstoqueId, DateTime Data, string? Tarefa, List<string>? Itens);
public record TarefaSemanaRequest(Guid EmpresaId, Guid LocalEstoqueId, DateTime InicioSemana, string Tarefa, Guid? UsuarioId);
public record EscalaDiaRequest(Guid UsuarioId, DateTime Data, string? Tipo, string? Horario, string? Observacao);
public record SalvarEscalaRequest(Guid EmpresaId, Guid LocalEstoqueId, List<EscalaDiaRequest> Dias);
