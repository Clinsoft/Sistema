using System.Security.Cryptography;
using System.Text;
using System.Text.RegularExpressions;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>
/// Ponto eletrônico próprio. Regras de confiabilidade:
///  • só marca em computador da loja AUTORIZADO pelo gestor (token no navegador);
///  • a colaboradora se identifica com PIN pessoal + FOTO pela webcam;
///  • hora do SERVIDOR; a marcação original nunca é alterada/apagada (hash encadeado);
///  • correção só por AJUSTE com justificativa e aprovação da outra parte;
///  • espelho mensal conferido e aceito (ou contestado) pela colaboradora, com hash do conteúdo.
/// </summary>
[ApiController]
[Route("api/ponto")]
[Authorize]
public partial class PontoController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private static readonly TimeZoneInfo Br = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    private static DateTime ParaBr(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Br);
    private static DateTime AgoraBr => ParaBr(DateTime.UtcNow);
    private bool Gestor => User.IsInRole("Administrador") || User.IsInRole("Gerente");
    private string? NomeUsuario => User.FindFirst("nome")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();
    private static string Sha(string s) => Convert.ToHexString(SHA256.HashData(Encoding.UTF8.GetBytes(s))).ToLowerInvariant();
    private string PastaFotos(DateTime d)
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "ponto", d.ToString("yyyy-MM"));
        Directory.CreateDirectory(p);
        return p;
    }

    // ═══════════════ Terminais (gestor) ═══════════════

    [HttpGet("terminais")]
    public async Task<IActionResult> Terminais([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var ts = await db.TerminaisPonto.AsNoTracking().Where(t => t.EmpresaId == empresaId && t.Ativo).OrderBy(t => t.Nome).ToListAsync(ct);
        return Ok(ts.Select(t => new { t.Id, t.Nome, loja = lojas.GetValueOrDefault(t.LocalEstoqueId), t.AutorizadoPor,
            criadoEm = ParaBr(t.CriadoEm).ToString("dd/MM/yyyy HH:mm") }));
    }

    public record TerminalReq(Guid EmpresaId, Guid LocalEstoqueId, string Nome);

    /// <summary>Autoriza ESTE computador: devolve o token (uma única vez) que o navegador guarda.</summary>
    [HttpPost("terminais")]
    public async Task<IActionResult> AutorizarTerminal([FromBody] TerminalReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var token = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
        var t = TerminalPonto.Criar(r.EmpresaId, r.LocalEstoqueId, string.IsNullOrWhiteSpace(r.Nome) ? "Computador da loja" : r.Nome.Trim(), Sha(token), NomeUsuario);
        db.TerminaisPonto.Add(t);
        await db.SaveChangesAsync(ct);
        return Ok(new { t.Id, token });
    }

    [HttpDelete("terminais/{id:guid}")]
    public async Task<IActionResult> DesativarTerminal(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var t = await db.TerminaisPonto.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (t is not null) { t.Desativar(); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    // ═══════════════ PIN (gestor define; colaboradora digita no terminal) ═══════════════

    public record PinReq(Guid EmpresaId, Guid UsuarioId, string Pin);

    [HttpPut("pin")]
    public async Task<IActionResult> DefinirPin([FromBody] PinReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        if (r.Pin is null || !PinRegex().IsMatch(r.Pin)) return BadRequest(new { mensagem = "O PIN precisa ter de 4 a 6 números." });
        var p = await db.PinsPonto.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == r.UsuarioId, ct);
        var h = BCrypt.Net.BCrypt.HashPassword(r.Pin);
        if (p is null) db.PinsPonto.Add(PinPonto.Criar(r.EmpresaId, r.UsuarioId, h)); else p.Trocar(h);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [GeneratedRegex(@"^\d{4,6}$")] private static partial Regex PinRegex();

    // ═══════════════ Terminal (quiosque) ═══════════════

    private async Task<TerminalPonto?> TerminalAtual(CancellationToken ct)
    {
        var tok = Request.Headers["X-Ponto-Terminal"].ToString();
        if (string.IsNullOrWhiteSpace(tok)) return null;
        var h = Sha(tok);
        return await db.TerminaisPonto.AsNoTracking().FirstOrDefaultAsync(t => t.TokenHash == h && t.Ativo, ct);
    }

    private async Task<(IActionResult? erro, PinPonto? pin)> ConferirPin(Guid empresaId, Guid usuarioId, string? pin, CancellationToken ct)
    {
        var p = await db.PinsPonto.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId, ct);
        if (p is null) return (BadRequest(new { mensagem = "PIN não cadastrado. Peça ao gestor para cadastrar seu PIN." }), null);
        if (p.BloqueadoAte is DateTime b && b > DateTime.UtcNow)
            return (BadRequest(new { mensagem = $"PIN bloqueado por tentativas erradas. Tente às {ParaBr(b):HH:mm}." }), null);
        if (string.IsNullOrEmpty(pin) || !BCrypt.Net.BCrypt.Verify(pin, p.PinHash))
        {
            p.Errou(); await db.SaveChangesAsync(ct);
            return (BadRequest(new { mensagem = "PIN incorreto." }), null);
        }
        p.Acertou();
        return (null, p);
    }

    [HttpGet("kiosk")]
    public async Task<IActionResult> Kiosk(CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return Ok(new { autorizado = false });
        var loja = await db.LocaisEstoque.AsNoTracking().Where(l => l.Id == t.LocalEstoqueId).Select(l => l.Nome).FirstOrDefaultAsync(ct);
        var pins = await db.PinsPonto.AsNoTracking().Where(p => p.EmpresaId == t.EmpresaId).Select(p => p.UsuarioId).ToListAsync(ct);
        // colaboradoras da loja + quem está escalada hoje nesta loja (cobertura)
        var hoje = AgoraBr.Date;
        var escaladas = await db.EscalasDia.AsNoTracking().Where(e => e.LocalEstoqueId == t.LocalEstoqueId && e.Data == hoje)
            .Select(e => e.UsuarioId).ToListAsync(ct);
        var us = (await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == t.EmpresaId && u.Ativo && u.Salario != null && u.Salario > 0
                && (u.LocalEstoqueId == t.LocalEstoqueId || escaladas.Contains(u.Id)))
            .OrderBy(u => u.Nome).Select(u => new { u.Id, u.Nome, u.Cargo }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo));
        return Ok(new { autorizado = true, terminal = t.Nome, loja, empresaId = t.EmpresaId,
            colaboradoras = us.Select(u => new { u.Id, u.Nome, temPin = pins.Contains(u.Id) }) });
    }

    public record IdReq(Guid UsuarioId, string Pin);

    /// <summary>Identifica a colaboradora no terminal: marcações de hoje, ajustes para ela aprovar e espelho pendente.</summary>
    [HttpPost("kiosk/identificar")]
    public async Task<IActionResult> Identificar([FromBody] IdReq r, CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return BadRequest(new { mensagem = "Computador não autorizado para ponto." });
        var (erro, _) = await ConferirPin(t.EmpresaId, r.UsuarioId, r.Pin, ct);
        if (erro is not null) return erro;
        await db.SaveChangesAsync(ct);
        return Ok(await Situacao(t.EmpresaId, r.UsuarioId, ct));
    }

    private async Task<object> Situacao(Guid empresaId, Guid usuarioId, CancellationToken ct)
    {
        var agora = AgoraBr; var hoje = agora.Date;
        var nome = await db.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        var marc = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId && m.Data == hoje)
            .OrderBy(m => m.DataHoraUtc).Select(m => new { m.DataHoraUtc, m.Codigo }).ToListAsync(ct);
        var escala = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && e.UsuarioId == usuarioId && e.Data == hoje)
            .Select(e => new { e.Tipo, e.Horario }).FirstOrDefaultAsync(ct);
        var ajustes = await db.AjustesPonto.AsNoTracking()
            .Where(a => a.EmpresaId == empresaId && a.UsuarioId == usuarioId && a.Status == "Pendente" && a.SolicitadoPor == "Gestor")
            .OrderBy(a => a.Data).ToListAsync(ct);
        var ajMarc = await MarcacoesPorId(ajustes.Where(a => a.MarcacaoId != null).Select(a => a.MarcacaoId!.Value).ToList(), ct);
        // espelho do mês anterior ainda não conferido (se ela teve marcação no mês)
        var ant = new DateTime(hoje.Year, hoje.Month, 1).AddMonths(-1);
        var teveMarc = await db.MarcacoesPonto.AnyAsync(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId
            && m.Data >= ant && m.Data < ant.AddMonths(1), ct);
        var conferido = await db.EspelhosPontoAceite.AnyAsync(e => e.EmpresaId == empresaId && e.UsuarioId == usuarioId
            && e.Ano == ant.Year && e.Mes == ant.Month, ct);
        string[] rotulos = ["Entrada", "Saída para intervalo", "Volta do intervalo", "Saída"];
        return new
        {
            nome, hoje = hoje.ToString("yyyy-MM-dd"), agora = agora.ToString("HH:mm"),
            escala = escala is null ? null : escala.Tipo == "Trabalho" ? escala.Horario ?? "Trabalho" : escala.Tipo,
            marcacoes = marc.Select((m, i) => new { hora = ParaBr(m.DataHoraUtc).ToString("HH:mm"), m.Codigo,
                rotulo = i < rotulos.Length ? rotulos[i] : (i % 2 == 0 ? "Entrada" : "Saída") }),
            proxima = marc.Count < rotulos.Length ? rotulos[marc.Count] : (marc.Count % 2 == 0 ? "Entrada" : "Saída"),
            ajustes = ajustes.Select(a => new
            {
                a.Id, data = a.Data.ToString("yyyy-MM-dd"), a.Tipo, a.Justificativa, a.SolicitanteNome,
                hora = a.Tipo == "Incluir" ? a.HoraLocal?.ToString("HH:mm") : ajMarc.GetValueOrDefault(a.MarcacaoId ?? Guid.Empty),
            }),
            espelhoPendente = teveMarc && !conferido ? new { ano = ant.Year, mes = ant.Month } : null,
        };
    }

    private async Task<Dictionary<Guid, string>> MarcacoesPorId(List<Guid> ids, CancellationToken ct)
        => (await db.MarcacoesPonto.AsNoTracking().Where(m => ids.Contains(m.Id)).Select(m => new { m.Id, m.DataHoraUtc }).ToListAsync(ct))
            .ToDictionary(m => m.Id, m => ParaBr(m.DataHoraUtc).ToString("HH:mm"));

    public record MarcarReq(Guid UsuarioId, string Pin, string Foto);

    [HttpPost("kiosk/marcar")]
    [RequestSizeLimit(3_000_000)]
    public async Task<IActionResult> Marcar([FromBody] MarcarReq r, CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return BadRequest(new { mensagem = "Computador não autorizado para ponto." });
        var (erro, _) = await ConferirPin(t.EmpresaId, r.UsuarioId, r.Pin, ct);
        if (erro is not null) return erro;

        // foto obrigatória (JPEG em base64 vindo da webcam)
        byte[] bytes;
        try { bytes = Convert.FromBase64String((r.Foto ?? "").Split(',').Last()); } catch { bytes = []; }
        if (bytes.Length < 3000 || bytes[0] != 0xFF || bytes[1] != 0xD8) return BadRequest(new { mensagem = "Foto não capturada. Libere a câmera e tente de novo." });

        var utc = DateTime.UtcNow; var br = ParaBr(utc);
        // evita marcação dupla por clique repetido (menos de 1 minuto)
        var ultima = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == t.EmpresaId && m.UsuarioId == r.UsuarioId)
            .OrderByDescending(m => m.DataHoraUtc).Select(m => (DateTime?)m.DataHoraUtc).FirstOrDefaultAsync(ct);
        if (ultima is DateTime u && (utc - u).TotalSeconds < 60) return BadRequest(new { mensagem = "Você acabou de marcar. Aguarde 1 minuto." });

        var fotoHash = Convert.ToHexString(SHA256.HashData(bytes)).ToLowerInvariant();
        var arquivo = $"{br:yyyy-MM}/{r.UsuarioId:N}_{utc:yyyyMMddHHmmss}.jpg";
        await System.IO.File.WriteAllBytesAsync(Path.Combine(PastaFotos(br), Path.GetFileName(arquivo)), bytes, ct);
        var anterior = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == t.EmpresaId)
            .OrderByDescending(m => m.DataHoraUtc).Select(m => m.Hash).FirstOrDefaultAsync(ct) ?? "inicio";
        var hash = Sha($"{anterior}|{r.UsuarioId}|{utc.Ticks}|{t.Id}|{fotoHash}");
        var m = MarcacaoPonto.Criar(t.EmpresaId, r.UsuarioId, t.LocalEstoqueId, t.Id, utc, br, arquivo, fotoHash, hash, Ip);
        db.MarcacoesPonto.Add(m);
        await db.SaveChangesAsync(ct);
        return Ok(new { hora = br.ToString("HH:mm:ss"), data = br.ToString("dd/MM/yyyy"), codigo = m.Codigo,
            situacao = await Situacao(t.EmpresaId, r.UsuarioId, ct) });
    }

    public record RespAjusteKioskReq(Guid UsuarioId, string Pin, bool Aprovar);

    [HttpPost("kiosk/ajustes/{id:guid}/responder")]
    public async Task<IActionResult> ResponderAjusteKiosk(Guid id, [FromBody] RespAjusteKioskReq r, CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return BadRequest(new { mensagem = "Computador não autorizado para ponto." });
        var (erro, _) = await ConferirPin(t.EmpresaId, r.UsuarioId, r.Pin, ct);
        if (erro is not null) return erro;
        var a = await db.AjustesPonto.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == r.UsuarioId && x.Status == "Pendente" && x.SolicitadoPor == "Gestor", ct);
        if (a is null) return NotFound();
        var nome = await db.Usuarios.AsNoTracking().Where(u => u.Id == r.UsuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        a.Responder(r.Aprovar, $"{nome} (colaboradora, PIN no terminal {t.Nome})", Ip);
        await db.SaveChangesAsync(ct);
        return Ok(await Situacao(t.EmpresaId, r.UsuarioId, ct));
    }

    public record AjusteKioskReq(Guid UsuarioId, string Pin, DateTime Data, string Hora, string Justificativa);

    /// <summary>A colaboradora pede inclusão de marcação esquecida (o gestor aprova).</summary>
    [HttpPost("kiosk/ajustes")]
    public async Task<IActionResult> PedirAjusteKiosk([FromBody] AjusteKioskReq r, CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return BadRequest(new { mensagem = "Computador não autorizado para ponto." });
        var (erro, _) = await ConferirPin(t.EmpresaId, r.UsuarioId, r.Pin, ct);
        if (erro is not null) return erro;
        if (!TimeSpan.TryParse(r.Hora, out var h)) return BadRequest(new { mensagem = "Hora inválida." });
        if (string.IsNullOrWhiteSpace(r.Justificativa) || r.Justificativa.Trim().Length < 5) return BadRequest(new { mensagem = "Explique o motivo." });
        if (r.Data.Date > AgoraBr.Date || r.Data.Date < AgoraBr.Date.AddDays(-35)) return BadRequest(new { mensagem = "Data fora do período permitido." });
        var nome = await db.Usuarios.AsNoTracking().Where(u => u.Id == r.UsuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct);
        db.AjustesPonto.Add(AjustePonto.Criar(t.EmpresaId, r.UsuarioId, r.Data, "Incluir", r.Data.Date + h, null, r.Justificativa.Trim(), "Colaboradora", nome));
        await db.SaveChangesAsync(ct);
        return Ok(await Situacao(t.EmpresaId, r.UsuarioId, ct));
    }

    public record EspelhoKioskReq(Guid UsuarioId, string Pin, int Ano, int Mes, bool? Concordou, string? Comentario);

    [HttpPost("kiosk/espelho")]
    public async Task<IActionResult> EspelhoKiosk([FromBody] EspelhoKioskReq r, CancellationToken ct)
    {
        var t = await TerminalAtual(ct);
        if (t is null) return BadRequest(new { mensagem = "Computador não autorizado para ponto." });
        var (erro, _) = await ConferirPin(t.EmpresaId, r.UsuarioId, r.Pin, ct);
        if (erro is not null) return erro;
        await db.SaveChangesAsync(ct);
        var esp = await MontarEspelho(t.EmpresaId, r.UsuarioId, r.Ano, r.Mes, ct);
        if (r.Concordou is bool c)
        {
            if (await db.EspelhosPontoAceite.AnyAsync(e => e.EmpresaId == t.EmpresaId && e.UsuarioId == r.UsuarioId && e.Ano == r.Ano && e.Mes == r.Mes, ct))
                return BadRequest(new { mensagem = "Este espelho já foi conferido." });
            if (!c && string.IsNullOrWhiteSpace(r.Comentario)) return BadRequest(new { mensagem = "Diga o que está errado." });
            db.EspelhosPontoAceite.Add(EspelhoPontoAceite.Criar(t.EmpresaId, r.UsuarioId, r.Ano, r.Mes, c, r.Comentario?.Trim(),
                Sha(esp.Texto), esp.Texto, Ip, Request.Headers.UserAgent.ToString() is var ua && ua.Length > 290 ? ua[..290] : Request.Headers.UserAgent.ToString()));
            await db.SaveChangesAsync(ct);
            return Ok(new { ok = true, situacao = await Situacao(t.EmpresaId, r.UsuarioId, ct) });
        }
        return Ok(esp);
    }

    // ═══════════════ Espelho / período (cálculo) ═══════════════

    public record DiaEspelho(string Data, string DiaSemana, string? Escala, List<string> Marcacoes, int Trabalhado, int Previsto, List<string> Obs);
    public record Espelho(string Nome, string? Cpf, int Ano, int Mes, List<DiaEspelho> Dias, int TotalTrabalhado, int TotalPrevisto, string Texto);

    private static int MinutosPrevistos(string? horario)
    {
        if (string.IsNullOrWhiteSpace(horario)) return 0;
        var tot = 0;
        foreach (Match m in Regex.Matches(horario, @"(\d{1,2})[:h](\d{2})\s*(?:-|–|às|a)\s*(\d{1,2})[:h](\d{2})"))
        {
            var ini = int.Parse(m.Groups[1].Value) * 60 + int.Parse(m.Groups[2].Value);
            var fim = int.Parse(m.Groups[3].Value) * 60 + int.Parse(m.Groups[4].Value);
            if (fim > ini) tot += fim - ini;
        }
        return tot;
    }

    private async Task<Espelho> MontarEspelho(Guid empresaId, Guid usuarioId, int ano, int mes, CancellationToken ct)
    {
        var ini = new DateTime(ano, mes, 1); var fim = ini.AddMonths(1);
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Id == usuarioId).Select(x => new { x.Nome, x.Cpf }).FirstAsync(ct);
        var marc = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId && m.Data >= ini && m.Data < fim)
            .Select(m => new { m.Id, m.Data, m.DataHoraUtc }).ToListAsync(ct);
        var aj = await db.AjustesPonto.AsNoTracking().Where(a => a.EmpresaId == empresaId && a.UsuarioId == usuarioId && a.Data >= ini && a.Data < fim
            && a.Status == "Aprovado").ToListAsync(ct);
        var esc = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && e.UsuarioId == usuarioId && e.Data >= ini && e.Data < fim)
            .Select(e => new { e.Data, e.Tipo, e.Horario }).ToListAsync(ct);
        var desconsideradas = aj.Where(a => a.Tipo == "Desconsiderar" && a.MarcacaoId != null).Select(a => a.MarcacaoId!.Value).ToHashSet();
        string[] ds = ["dom", "seg", "ter", "qua", "qui", "sex", "sáb"];
        var dias = new List<DiaEspelho>();
        for (var d = ini; d < fim && d <= AgoraBr.Date; d = d.AddDays(1))
        {
            var e = esc.FirstOrDefault(x => x.Data == d);
            var horas = marc.Where(m => m.Data == d && !desconsideradas.Contains(m.Id)).Select(m => (ParaBr(m.DataHoraUtc), false))
                .Concat(aj.Where(a => a.Tipo == "Incluir" && a.Data == d && a.HoraLocal != null).Select(a => (a.HoraLocal!.Value, true)))
                .OrderBy(x => x.Item1).ToList();
            var trab = 0;
            for (var i = 0; i + 1 < horas.Count; i += 2) trab += (int)(horas[i + 1].Item1 - horas[i].Item1).TotalMinutes;
            var prev = e?.Tipo == "Trabalho" ? MinutosPrevistos(e.Horario) : 0;
            var obs = new List<string>();
            if (horas.Count % 2 == 1) obs.Add("marcação ímpar");
            if (e?.Tipo == "Trabalho" && horas.Count == 0 && d < AgoraBr.Date) obs.Add("sem marcação");
            if (horas.Any(h => h.Item2)) obs.Add("com ajuste");
            if (desconsideradas.Count > 0 && marc.Any(m => m.Data == d && desconsideradas.Contains(m.Id))) obs.Add("marcação desconsiderada");
            var escTxt = e is null ? null : e.Tipo == "Trabalho" ? (e.Horario ?? "Trabalho") : e.Tipo == "Ferias" ? "Férias" : e.Tipo;
            if (e is null && horas.Count == 0) continue;
            dias.Add(new(d.ToString("yyyy-MM-dd"), ds[(int)d.DayOfWeek], escTxt,
                horas.Select(h => h.Item1.ToString("HH:mm") + (h.Item2 ? "*" : "")).ToList(), trab, prev, obs));
        }
        var tt = dias.Sum(x => x.Trabalhado); var tp = dias.Sum(x => x.Previsto);
        var sb = new StringBuilder();
        sb.AppendLine($"ESPELHO DE PONTO {mes:00}/{ano} — {u.Nome} — CPF {u.Cpf}");
        foreach (var d in dias)
            sb.AppendLine($"{d.Data} {d.DiaSemana} | escala: {d.Escala ?? "-"} | {string.Join(" ", d.Marcacoes)} | {d.Trabalhado / 60}h{d.Trabalhado % 60:00} | {string.Join(", ", d.Obs)}");
        sb.AppendLine($"TOTAL trabalhado {tt / 60}h{tt % 60:00} | previsto {tp / 60}h{tp % 60:00} | (*) = ajuste aprovado");
        return new(u.Nome, u.Cpf, ano, mes, dias, tt, tp, sb.ToString());
    }

    // ═══════════════ Gestão ═══════════════

    /// <summary>Visão do período por colaboradora (marcações, escala, horas, ajustes).</summary>
    [HttpGet("periodo")]
    public async Task<IActionResult> Periodo([FromQuery] Guid empresaId, [FromQuery] int ano, [FromQuery] int mes, [FromQuery] Guid? usuarioId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var ini = new DateTime(ano, mes, 1);
        var us = (await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Salario != null && u.Salario > 0 && (usuarioId == null || u.Id == usuarioId)
                && (u.Ativo || db.MarcacoesPonto.Any(m => m.UsuarioId == u.Id && m.Data >= ini)))
            .OrderBy(u => u.Nome).Select(u => new { u.Id, u.Cargo }).ToListAsync(ct)).Where(u => !RhController.EhSocio(u.Cargo)).ToList();
        var aceites = await db.EspelhosPontoAceite.AsNoTracking().Where(e => e.EmpresaId == empresaId && e.Ano == ano && e.Mes == mes)
            .ToDictionaryAsync(e => e.UsuarioId, e => new { e.Concordou, e.Comentario, em = ParaBr(e.CriadoEm).ToString("dd/MM/yyyy HH:mm") }, ct);
        var pins = await db.PinsPonto.AsNoTracking().Where(p => p.EmpresaId == empresaId).Select(p => p.UsuarioId).ToListAsync(ct);
        var lista = new List<object>();
        foreach (var u in us)
        {
            var e = await MontarEspelho(empresaId, u.Id, ano, mes, ct);
            lista.Add(new { usuarioId = u.Id, e.Nome, temPin = pins.Contains(u.Id), e.Dias, e.TotalTrabalhado, e.TotalPrevisto,
                aceite = aceites.GetValueOrDefault(u.Id) });
        }
        return Ok(lista);
    }

    /// <summary>Marcações originais de um dia (com foto), para conferência e para pedir ajuste.</summary>
    [HttpGet("dia")]
    public async Task<IActionResult> Dia([FromQuery] Guid empresaId, [FromQuery] Guid usuarioId, [FromQuery] DateTime data, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var terms = await db.TerminaisPonto.AsNoTracking().Where(t => t.EmpresaId == empresaId).ToDictionaryAsync(t => t.Id, t => t.Nome, ct);
        var ms = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == empresaId && m.UsuarioId == usuarioId && m.Data == data.Date)
            .OrderBy(m => m.DataHoraUtc).ToListAsync(ct);
        var aj = await db.AjustesPonto.AsNoTracking().Where(a => a.EmpresaId == empresaId && a.UsuarioId == usuarioId && a.Data == data.Date)
            .OrderBy(a => a.CriadoEm).ToListAsync(ct);
        var ajMarc = await MarcacoesPorId(aj.Where(a => a.MarcacaoId != null).Select(a => a.MarcacaoId!.Value).ToList(), ct);
        return Ok(new
        {
            marcacoes = ms.Select(m => new { m.Id, hora = ParaBr(m.DataHoraUtc).ToString("HH:mm:ss"), m.Codigo, terminal = terms.GetValueOrDefault(m.TerminalId),
                desconsiderada = aj.Any(a => a.MarcacaoId == m.Id && a.Status == "Aprovado") }),
            ajustes = aj.Select(a => new { a.Id, a.Tipo, hora = a.Tipo == "Incluir" ? a.HoraLocal?.ToString("HH:mm") : ajMarc.GetValueOrDefault(a.MarcacaoId ?? Guid.Empty),
                a.Justificativa, a.SolicitadoPor, a.SolicitanteNome, a.Status, a.RespondidoPor,
                respondidoEm = a.RespondidoEm is DateTime r ? ParaBr(r).ToString("dd/MM HH:mm") : null }),
        });
    }

    [HttpGet("foto/{id:guid}")]
    public async Task<IActionResult> Foto(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var m = await db.MarcacoesPonto.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (m is null) return NotFound();
        var c = Path.Combine(env.ContentRootPath, "App_Data", "ponto", m.Foto.Replace('/', Path.DirectorySeparatorChar));
        return System.IO.File.Exists(c) ? PhysicalFile(c, "image/jpeg") : NotFound();
    }

    public record AjusteGestorReq(Guid EmpresaId, Guid UsuarioId, DateTime Data, string Tipo, string? Hora, Guid? MarcacaoId, string Justificativa);

    /// <summary>Gestor pede ajuste — só vale depois que a colaboradora aprovar no terminal.</summary>
    [HttpPost("ajustes")]
    public async Task<IActionResult> PedirAjuste([FromBody] AjusteGestorReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        if (string.IsNullOrWhiteSpace(r.Justificativa) || r.Justificativa.Trim().Length < 5) return BadRequest(new { mensagem = "Escreva a justificativa." });
        DateTime? hora = null;
        if (r.Tipo == "Incluir")
        {
            if (!TimeSpan.TryParse(r.Hora, out var h)) return BadRequest(new { mensagem = "Hora inválida." });
            hora = r.Data.Date + h;
        }
        else if (r.Tipo != "Desconsiderar" || r.MarcacaoId is null) return BadRequest(new { mensagem = "Ajuste inválido." });
        db.AjustesPonto.Add(AjustePonto.Criar(r.EmpresaId, r.UsuarioId, r.Data, r.Tipo, hora, r.MarcacaoId, r.Justificativa.Trim(), "Gestor", NomeUsuario));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("ajustes")]
    public async Task<IActionResult> Ajustes([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var q = await (from a in db.AjustesPonto.AsNoTracking()
                       join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                       where a.EmpresaId == empresaId && (a.Status == "Pendente" || a.CriadoEm >= DateTime.UtcNow.AddDays(-45))
                       orderby a.Status descending, a.Data descending
                       select new { a, u.Nome }).ToListAsync(ct);
        var ajMarc = await MarcacoesPorId(q.Where(x => x.a.MarcacaoId != null).Select(x => x.a.MarcacaoId!.Value).ToList(), ct);
        return Ok(q.Select(x => new
        {
            x.a.Id, x.a.UsuarioId, x.Nome, data = x.a.Data.ToString("yyyy-MM-dd"), x.a.Tipo,
            hora = x.a.Tipo == "Incluir" ? x.a.HoraLocal?.ToString("HH:mm") : ajMarc.GetValueOrDefault(x.a.MarcacaoId ?? Guid.Empty),
            x.a.Justificativa, x.a.SolicitadoPor, x.a.SolicitanteNome, x.a.Status, x.a.RespondidoPor,
            aguardando = x.a.Status == "Pendente" ? (x.a.SolicitadoPor == "Gestor" ? "Colaboradora (no terminal)" : "Gestor") : null,
        }));
    }

    [HttpPost("ajustes/{id:guid}/responder")]
    public async Task<IActionResult> ResponderAjuste(Guid id, [FromQuery] bool aprovar, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var a = await db.AjustesPonto.FirstOrDefaultAsync(x => x.Id == id && x.Status == "Pendente" && x.SolicitadoPor == "Colaboradora", ct);
        if (a is null) return NotFound();
        a.Responder(aprovar, $"{NomeUsuario} (gestor)", Ip);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("ajustes/{id:guid}")]
    public async Task<IActionResult> CancelarAjuste(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var a = await db.AjustesPonto.FirstOrDefaultAsync(x => x.Id == id && x.Status == "Pendente", ct);
        if (a is not null) { a.Responder(false, $"{NomeUsuario} (cancelado pelo gestor)", Ip); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    [HttpGet("espelho")]
    public async Task<IActionResult> EspelhoGestor([FromQuery] Guid empresaId, [FromQuery] Guid usuarioId, [FromQuery] int ano, [FromQuery] int mes, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var e = await MontarEspelho(empresaId, usuarioId, ano, mes, ct);
        var ac = await db.EspelhosPontoAceite.AsNoTracking().FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId && x.Ano == ano && x.Mes == mes, ct);
        return Ok(new { espelho = e, aceite = ac is null ? null : new { ac.Concordou, ac.Comentario, ac.ConteudoHash, ac.ConteudoTexto, ac.Ip,
            em = ParaBr(ac.CriadoEm).ToString("dd/MM/yyyy HH:mm") } });
    }

    /// <summary>
    /// Resumo do mês para a folha: horas extras, atrasos/saídas antes, faltas, atestados, dias sem marcação e feriados
    /// trabalhados. Tolerância do art. 58 §1º CLT: diferença de até 10 min no dia não conta.
    /// </summary>
    [HttpGet("folha")]
    public async Task<IActionResult> ResumoFolha([FromQuery] Guid empresaId, [FromQuery] int ano, [FromQuery] int mes, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var ini = new DateTime(ano, mes, 1); var fim = ini.AddMonths(1);
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var comMovimento = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && e.Data >= ini && e.Data < fim).Select(e => e.UsuarioId)
            .Union(db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == empresaId && m.Data >= ini && m.Data < fim).Select(m => m.UsuarioId))
            .Distinct().ToListAsync(ct);
        var pessoas = (await db.Usuarios.AsNoTracking().Where(u => comMovimento.Contains(u.Id) && u.Salario > 0)
                .Select(u => new { u.Id, u.Nome, u.Cargo, u.Cpf, u.LocalEstoqueId, u.Salario }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo) && (localEstoqueId == null || u.LocalEstoqueId == localEstoqueId)).OrderBy(u => u.Nome).ToList();
        var feriados = await RhExtrasController.CalcularTrabalhados(db, empresaId, ini, fim.AddDays(-1), ct);
        var esc = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && e.Data >= ini && e.Data < fim)
            .Select(e => new { e.UsuarioId, e.Tipo }).ToListAsync(ct);
        var linhas = new List<object>();
        var csv = new StringBuilder("Nome;CPF;Loja;Trabalhado;Previsto;Extras;Atrasos/saidas;Saldo;Faltas;Atestados;Dias sem marcacao;Feriados em dobro;Feriados c/ folga;Feriados sem definicao\n");
        foreach (var p in pessoas)
        {
            var e = await MontarEspelho(empresaId, p.Id, ano, mes, ct);
            int extras = 0, atrasos = 0, semMarc = 0, impares = 0;
            foreach (var d in e.Dias)
            {
                if (d.Obs.Contains("sem marcação")) { semMarc++; continue; }
                if (d.Obs.Contains("marcação ímpar")) impares++;
                if (d.Previsto == 0 && d.Trabalhado == 0) continue;
                var dif = d.Trabalhado - d.Previsto;
                if (Math.Abs(dif) <= 10) continue;
                if (dif > 0) extras += dif; else atrasos += -dif;
            }
            var fer = feriados.Where(f => f.UsuarioId == p.Id).ToList();
            var faltas = esc.Count(x => x.UsuarioId == p.Id && x.Tipo == "Falta");
            var atest = esc.Count(x => x.UsuarioId == p.Id && x.Tipo == "Atestado");
            var loja = p.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : "";
            var ferDobra = fer.Count(f => f.Compensacao == "Dobra"); var ferFolga = fer.Count(f => f.Compensacao == "Folga"); var ferSem = fer.Count(f => f.Compensacao == null);
            linhas.Add(new
            {
                usuarioId = p.Id, nome = p.Nome, loja, trabalhado = e.TotalTrabalhado, previsto = e.TotalPrevisto, extras, atrasos, saldo = extras - atrasos,
                faltas, atestados = atest, semMarcacao = semMarc, impares,
                feriados = fer.Select(f => new { data = f.Data.ToString("yyyy-MM-dd"), f.Feriado, f.Compensacao, folgaEm = f.FolgaEm?.ToString("yyyy-MM-dd") }),
                feriadosDobra = ferDobra, feriadosFolga = ferFolga, feriadosSemDefinicao = ferSem,
                valorHora = p.Salario is decimal sal ? Math.Round(sal / 220m, 2) : 0,
            });
            static string H(int m) => $"{(m < 0 ? "-" : "")}{Math.Abs(m) / 60}:{Math.Abs(m) % 60:00}";
            csv.Append($"{p.Nome};{p.Cpf};{loja};{H(e.TotalTrabalhado)};{H(e.TotalPrevisto)};{H(extras)};{H(atrasos)};{H(extras - atrasos)};{faltas};{atest};{semMarc};{ferDobra};{ferFolga};{ferSem}\n");
        }
        return Ok(new { linhas, csv = csv.ToString() });
    }

    /// <summary>Confere a corrente de hashes: prova que nenhuma marcação foi alterada ou apagada.</summary>
    [HttpGet("verificar")]
    public async Task<IActionResult> Verificar([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var ms = await db.MarcacoesPonto.AsNoTracking().Where(m => m.EmpresaId == empresaId).OrderBy(m => m.DataHoraUtc)
            .Select(m => new { m.UsuarioId, m.DataHoraUtc, m.TerminalId, m.FotoHash, m.Hash }).ToListAsync(ct);
        var ant = "inicio"; var quebras = 0;
        foreach (var m in ms)
        {
            if (Sha($"{ant}|{m.UsuarioId}|{m.DataHoraUtc.Ticks}|{m.TerminalId}|{m.FotoHash}") != m.Hash) quebras++;
            ant = m.Hash;
        }
        return Ok(new { total = ms.Count, integro = quebras == 0, quebras });
    }
}
