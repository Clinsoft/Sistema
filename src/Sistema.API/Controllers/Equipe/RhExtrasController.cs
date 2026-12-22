using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Domain.Financeiro.Entities;
using Sistema.Domain.Vendas.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Equipe;
using Sistema.Infrastructure.Jobs;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Utilidades comuns do RH (data BR, arquivos, avos).</summary>
public static class RhUtil
{
    public static readonly TimeZoneInfo Br = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
    public static DateTime HojeBr => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow, Br).Date;
    public static DateTime ParaBr(DateTime utc) => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), Br);
    public static decimal R(decimal v) => Math.Round(v, 2, MidpointRounding.AwayFromZero);
    public static string Sha(byte[] b) => Convert.ToHexString(SHA256.HashData(b)).ToLowerInvariant();
    public static string Sha(string s) => Sha(Encoding.UTF8.GetBytes(s));

    /// <summary>Avos: cada mês civil conta se tiver ≥15 dias no intervalo.</summary>
    public static int AvosCivis(DateTime ini, DateTime fim)
    {
        var n = 0;
        for (var m = new DateTime(ini.Year, ini.Month, 1); m <= fim; m = m.AddMonths(1))
        {
            var a = ini > m ? ini : m;
            var ultimo = m.AddMonths(1).AddDays(-1);
            var b = fim < ultimo ? fim : ultimo;
            if ((b - a).Days + 1 >= 15) n++;
        }
        return n;
    }

    /// <summary>Domingo de Páscoa (algoritmo de Meeus).</summary>
    public static DateTime Pascoa(int ano)
    {
        int a = ano % 19, b = ano / 100, c = ano % 100, d = b / 4, e = b % 4, f = (b + 8) / 25, g = (b - f + 1) / 3,
            h = (19 * a + b - d - g + 15) % 30, i = c / 4, k = c % 4, l = (32 + 2 * e + 2 * i - h - k) % 7,
            m = (a + 11 * h + 22 * l) / 451, mes = (h + l - 7 * m + 114) / 31, dia = ((h + l - 7 * m + 114) % 31) + 1;
        return new DateTime(ano, mes, dia);
    }

    public static DateTime ProximoDiaUtil(DateTime d)
    {
        var x = d.Date.AddDays(1);
        while (x.DayOfWeek is DayOfWeek.Saturday or DayOfWeek.Sunday) x = x.AddDays(1);
        return x;
    }
}

/// <summary>
/// RH (gestor): 13º salário, feriados e compensação, holerites, comunicados, pedidos de férias,
/// checklist de desligamento, indicadores e acidentes de trabalho (CAT).
/// </summary>
[ApiController]
[Route("api/rh-extra")]
[Authorize(Roles = "Administrador,Gerente")]
public class RhExtrasController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private string? NomeUsuario => User.FindFirst("nome")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value;
    private string Pasta(string sub)
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", sub);
        Directory.CreateDirectory(p);
        return p;
    }

    private async Task<Dictionary<Guid, string>> Lojas(Guid empresaId, CancellationToken ct)
        => await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);

    private async Task<List<(Guid Id, string Nome, string? Cargo, Guid? Loja, DateTime? Adm, decimal Salario, bool Ativo)>> Clt(Guid empresaId, bool soAtivos, CancellationToken ct)
        => (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && (!soAtivos || u.Ativo) && u.Salario != null && u.Salario > 0)
                .Select(u => new { u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.DataAdmissao, u.Salario, u.Ativo }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo)).OrderBy(u => u.Nome)
            .Select(u => (u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.DataAdmissao, u.Salario!.Value, u.Ativo)).ToList();

    [HttpGet("colaboradores")]
    public async Task<IActionResult> Colaboradores([FromQuery] Guid empresaId, [FromQuery] bool inativos, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        return Ok((await Clt(empresaId, !inativos, ct)).Select(c => new { id = c.Id, nome = c.Nome, ativo = c.Ativo,
            loja = c.Loja is Guid g && lojas.TryGetValue(g, out var n) ? n : null, localEstoqueId = c.Loja }));
    }

    /// <summary>Dados da pessoa para o pedido de exame demissional: ficha do RH e, no que faltar, o que ela preencheu na admissão.</summary>
    [HttpGet("desligamentos/pessoa/{usuarioId:guid}")]
    public async Task<IActionResult> PessoaExame(Guid usuarioId, [FromQuery] Guid empresaId, CancellationToken ct)
    {
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Id == usuarioId && x.EmpresaId == empresaId)
            .Select(x => new { x.Nome, x.Cpf, x.Cargo }).FirstOrDefaultAsync(ct);
        if (u is null) return NotFound();
        var f = await db.FichasColaborador.AsNoTracking().FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId, ct);
        string? rg = f?.Rg, nasc = f?.DataNascimento?.ToString("yyyy-MM-dd");
        if ((rg is null || nasc is null) && !string.IsNullOrEmpty(u.Cpf))
        {
            var json = await db.AdmissoesProcesso.AsNoTracking().Where(p => p.EmpresaId == empresaId && p.Cpf == u.Cpf && p.DadosJson != null)
                .OrderByDescending(p => p.CriadoEm).Select(p => p.DadosJson).FirstOrDefaultAsync(ct);
            try
            {
                if (json is not null)
                {
                    using var d = JsonDocument.Parse(json);
                    string? Campo(string k) => d.RootElement.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String && v.GetString() is { Length: > 0 } s ? s : null;
                    rg ??= Campo("rg"); nasc ??= Campo("dataNascimento");
                }
            }
            catch (JsonException) { /* sem dados da admissão */ }
        }
        return Ok(new { nome = u.Nome, cpf = u.Cpf, funcao = u.Cargo, rg, dataNascimento = nasc });
    }

    // ═══════════════ 1) 13º salário ═══════════════

    private const string Desc13 = "13º salário";

    private async Task<(List<Linha13> linhas, int ano)> Calcular13(Guid empresaId, int ano, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var lista = new List<Linha13>();
        // Lançamentos de 13º já existentes por colaboradora (inclui os feitos à mão, ex.: "13º SALÁRIO ADIANTADO")
        var lanc = (await db.LancamentosFinanceiros.AsNoTracking()
            .Where(l => l.EmpresaId == empresaId && l.ColaboradorId != null && l.Descricao.Contains("13") && l.Status != StatusLancamento.Cancelado && l.DataVencimento.Year == ano)
            .Select(l => new { l.Descricao, l.ColaboradorId, l.ValorOriginal }).ToListAsync(ct))
            .Select(l => new { l.ColaboradorId, l.ValorOriginal, D = l.Descricao.ToUpperInvariant() })
            .Where(l => l.D.Contains("13º") || l.D.Contains("13O") || l.D.Contains("DÉCIMO") || l.D.Contains("DECIMO"))
            .Select(l => new { l.ColaboradorId, l.ValorOriginal, Parc = l.D.Contains("2ª") || l.D.Contains("2A PARC") ? 2 : 1 }).ToList();
        var passou1 = RhUtil.HojeBr > new DateTime(ano, 11, 30);
        foreach (var c in await Clt(empresaId, true, ct))
        {
            if (c.Adm is null || c.Adm.Value.Year > ano) continue;
            var ini = c.Adm.Value.Date > new DateTime(ano, 1, 1) ? c.Adm.Value.Date : new DateTime(ano, 1, 1);
            var avos = RhUtil.AvosCivis(ini, new DateTime(ano, 12, 31));
            if (avos == 0) continue;
            var bruto = RhUtil.R(c.Salario / 12m * avos);
            var inss = FolhaPagamentoJob.InssEmpregado(bruto);
            var pagos1 = lanc.Where(l => l.ColaboradorId == c.Id && l.Parc == 1).ToList();
            var lancada1 = pagos1.Count > 0;
            // 1ª parcela: o valor realmente lançado/pago; se não houve e o prazo (30/11) passou, tudo vai na 2ª
            var p1 = lancada1 ? pagos1.Sum(l => l.ValorOriginal) : passou1 ? 0 : RhUtil.R(bruto / 2m);
            var p2 = Math.Max(0, RhUtil.R(bruto - inss - p1));
            var fgts = RhUtil.R(bruto * 0.08m);
            lista.Add(new(c.Id, c.Nome, c.Loja, c.Loja is Guid g && lojas.TryGetValue(g, out var n) ? n : "Sem loja",
                c.Salario, avos, bruto, p1, inss, p2, fgts, lancada1 || passou1,
                lanc.Any(l => l.ColaboradorId == c.Id && l.Parc == 2),
                lancada1 ? "1ª já lançada/paga" : passou1 ? "sem 1ª parcela — vai inteira na 2ª" : null));
        }
        return (lista, ano);
    }

    public record Linha13(Guid UsuarioId, string Nome, Guid? LocalEstoqueId, string Loja, decimal Salario, int Avos, decimal Bruto,
        decimal Parcela1, decimal Inss, decimal Parcela2, decimal Fgts, bool Lancada1, bool Lancada2, string? Obs);

    [HttpGet("13")]
    public async Task<IActionResult> DecimoTerceiro([FromQuery] Guid empresaId, [FromQuery] int ano, CancellationToken ct)
    {
        var (l, _) = await Calcular13(empresaId, ano, ct);
        return Ok(new
        {
            linhas = l,
            prazo1 = new DateTime(ano, 11, 30).ToString("yyyy-MM-dd"),
            prazo2 = new DateTime(ano, 12, 20).ToString("yyyy-MM-dd"),
            porLoja = l.GroupBy(x => x.Loja).Select(g => new { loja = g.Key, bruto = g.Sum(x => x.Bruto), parcela1 = g.Sum(x => x.Parcela1),
                parcela2 = g.Sum(x => x.Parcela2), inss = g.Sum(x => x.Inss), fgts = g.Sum(x => x.Fgts), custo = g.Sum(x => x.Bruto + x.Fgts) }),
            total = new { bruto = l.Sum(x => x.Bruto), parcela1 = l.Sum(x => x.Parcela1), parcela2 = l.Sum(x => x.Parcela2),
                inss = l.Sum(x => x.Inss), fgts = l.Sum(x => x.Fgts), custo = l.Sum(x => x.Bruto + x.Fgts) },
        });
    }

    public record Lancar13Req(Guid EmpresaId, int Ano, int Parcela);

    /// <summary>Lança a parcela do 13º em Contas a Pagar: líquido por colaboradora + INSS e FGTS por loja.</summary>
    [HttpPost("13/lancar")]
    public async Task<IActionResult> Lancar13([FromBody] Lancar13Req r, CancellationToken ct)
    {
        if (r.Parcela is not (1 or 2)) return BadRequest(new { mensagem = "Parcela inválida." });
        var (l, ano) = await Calcular13(r.EmpresaId, r.Ano, ct);
        var pend = l.Where(x => r.Parcela == 1 ? !x.Lancada1 : !x.Lancada2).ToList();
        if (pend.Count == 0) return BadRequest(new { mensagem = $"A {r.Parcela}ª parcela já foi lançada para todas." });
        var venc = r.Parcela == 1 ? new DateTime(ano, 11, 30) : new DateTime(ano, 12, 20);
        if (venc < RhUtil.HojeBr) venc = RhUtil.HojeBr;
        var n = 0;
        foreach (var x in pend)
        {
            var valor = r.Parcela == 1 ? x.Parcela1 : x.Parcela2;
            if (valor <= 0) continue;
            var lf = LancamentoFinanceiro.Criar(r.EmpresaId, TipoLancamento.ContaPagar, $"{Desc13} {r.Parcela}ª parcela {ano} — {x.Nome}", valor, venc,
                documentoOrigem: $"13SAL{ano}P{r.Parcela}", colaboradorId: x.UsuarioId, localEstoqueId: x.LocalEstoqueId);
            lf.DefinirClassificacao("Pessoas", x.Nome, $"{x.Avos}/12 avos sobre R$ {x.Salario:N2}. Previsão — conferir com o contador (médias de horas extras/comissões não incluídas).");
            db.LancamentosFinanceiros.Add(lf); n++;
        }
        // Encargos por loja: FGTS 8% da parcela (vence dia 20 do mês seguinte) e INSS retido (só na 2ª, vence 20/12)
        foreach (var g in pend.GroupBy(x => (x.LocalEstoqueId, x.Loja)))
        {
            var fgts = RhUtil.R(g.Sum(x => r.Parcela == 1 ? x.Parcela1 : x.Bruto - x.Parcela1) * 0.08m);
            if (fgts > 0)
            {
                var vf = r.Parcela == 1 ? new DateTime(ano, 12, 20) : new DateTime(ano + 1, 1, 20);
                var lf = LancamentoFinanceiro.Criar(r.EmpresaId, TipoLancamento.ContaPagar, $"FGTS {Desc13} {r.Parcela}ª parcela {ano} — {g.Key.Loja}", fgts, vf,
                    documentoOrigem: $"13SAL{ano}P{r.Parcela}", localEstoqueId: g.Key.LocalEstoqueId);
                lf.DefinirClassificacao("Impostos", "FGTS Digital", "FGTS 8% sobre o 13º (previsão).");
                db.LancamentosFinanceiros.Add(lf); n++;
            }
            if (r.Parcela == 2)
            {
                var inss = g.Sum(x => x.Inss);
                if (inss > 0)
                {
                    var lf = LancamentoFinanceiro.Criar(r.EmpresaId, TipoLancamento.ContaPagar, $"INSS {Desc13} {ano} — {g.Key.Loja}", inss, new DateTime(ano, 12, 20),
                        documentoOrigem: $"13SAL{ano}P2", localEstoqueId: g.Key.LocalEstoqueId);
                    lf.DefinirClassificacao("Impostos", "INSS (DCTFWeb)", "INSS descontado das colaboradoras sobre o 13º — recolher via DCTFWeb até 20/12.");
                    db.LancamentosFinanceiros.Add(lf); n++;
                }
            }
        }
        // A 2ª parcela substitui a provisão mensal de 13º (gerada pelo "Prever folha") ainda em aberto — evita contar em dobro
        var canceladas = 0;
        if (r.Parcela == 2)
        {
            var prov = await db.LancamentosFinanceiros.Where(l => l.EmpresaId == r.EmpresaId && l.Descricao.StartsWith("Provisão 13º salário")
                && l.Status == StatusLancamento.EmAberto && l.DataVencimento.Year == ano).ToListAsync(ct);
            foreach (var pv in prov) { pv.Cancelar(); canceladas++; }
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { contas = n, provisoesCanceladas = canceladas });
    }

    // ═══════════════ 6) Feriados ═══════════════

    [HttpGet("feriados")]
    public async Task<IActionResult> Feriados([FromQuery] Guid empresaId, [FromQuery] int ano, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var ini = new DateTime(ano, 1, 1); var fim = new DateTime(ano + 1, 1, 1);
        var l = await db.Feriados.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.Data >= ini && f.Data < fim).OrderBy(f => f.Data).ToListAsync(ct);
        return Ok(l.Select(f => new { f.Id, data = f.Data.ToString("yyyy-MM-dd"), f.Nome, f.LocalEstoqueId,
            loja = f.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : "Todas as lojas" }));
    }

    public record FeriadoReq(Guid EmpresaId, DateTime Data, string Nome, Guid? LocalEstoqueId);

    [HttpPost("feriados")]
    public async Task<IActionResult> CriarFeriado([FromBody] FeriadoReq r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Nome)) return BadRequest(new { mensagem = "Informe o nome do feriado." });
        if (await db.Feriados.AnyAsync(f => f.EmpresaId == r.EmpresaId && f.Data == r.Data.Date && f.LocalEstoqueId == r.LocalEstoqueId, ct))
            return BadRequest(new { mensagem = "Já existe feriado nessa data." });
        db.Feriados.Add(new Feriado { EmpresaId = r.EmpresaId, Data = r.Data.Date, Nome = r.Nome.Trim(), LocalEstoqueId = r.LocalEstoqueId });
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpDelete("feriados/{id:guid}")]
    public async Task<IActionResult> ExcluirFeriado(Guid id, CancellationToken ct)
    {
        var f = await db.Feriados.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (f is not null) { db.Feriados.Remove(f); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    /// <summary>Cadastra os feriados nacionais e o estadual de SP do ano (os municipais o gestor inclui).</summary>
    [HttpPost("feriados/nacionais")]
    public async Task<IActionResult> FeriadosNacionais([FromQuery] Guid empresaId, [FromQuery] int ano, CancellationToken ct)
    {
        var p = RhUtil.Pascoa(ano);
        var lista = new (DateTime, string)[]
        {
            (new(ano, 1, 1), "Confraternização Universal"), (p.AddDays(-2), "Sexta-feira Santa"), (new(ano, 4, 21), "Tiradentes"),
            (new(ano, 5, 1), "Dia do Trabalho"), (new(ano, 7, 9), "Revolução Constitucionalista (SP)"), (new(ano, 9, 7), "Independência"),
            (new(ano, 10, 12), "Nossa Senhora Aparecida"), (new(ano, 11, 2), "Finados"), (new(ano, 11, 15), "Proclamação da República"),
            (new(ano, 11, 20), "Dia da Consciência Negra"), (new(ano, 12, 25), "Natal"),
        };
        var existentes = await db.Feriados.Where(f => f.EmpresaId == empresaId && f.LocalEstoqueId == null && f.Data.Year == ano).Select(f => f.Data).ToListAsync(ct);
        var n = 0;
        foreach (var (d, nome) in lista.Where(x => !existentes.Contains(x.Item1)))
        { db.Feriados.Add(new Feriado { EmpresaId = empresaId, Data = d, Nome = nome }); n++; }
        await db.SaveChangesAsync(ct);
        return Ok(new { incluidos = n });
    }

    /// <summary>Quem trabalhou (escala "Trabalho" ou marcou ponto) em dia de feriado, e a compensação definida.</summary>
    public static async Task<List<FeriadoTrab>> CalcularTrabalhados(SistemaDbContext db, Guid empresaId, DateTime ini, DateTime fim, CancellationToken ct)
    {
        var fer = await db.Feriados.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.Data >= ini && f.Data <= fim).ToListAsync(ct);
        if (fer.Count == 0) return [];
        var datas = fer.Select(f => f.Data).Distinct().ToList();
        var esc = await (from e in db.EscalasDia.AsNoTracking()
                         join u in db.Usuarios.AsNoTracking() on e.UsuarioId equals u.Id
                         where e.EmpresaId == empresaId && datas.Contains(e.Data) && e.Tipo == "Trabalho"
                         select new { e.UsuarioId, u.Nome, u.Cargo, e.LocalEstoqueId, e.Data }).ToListAsync(ct);
        var marc = await (from m in db.MarcacoesPonto.AsNoTracking()
                          join u in db.Usuarios.AsNoTracking() on m.UsuarioId equals u.Id
                          where m.EmpresaId == empresaId && datas.Contains(m.Data)
                          select new { m.UsuarioId, u.Nome, u.Cargo, LocalEstoqueId = (Guid?)u.LocalEstoqueId, m.Data }).Distinct().ToListAsync(ct);
        var comp = await db.FeriadosTrabalhados.AsNoTracking().Where(f => f.EmpresaId == empresaId && datas.Contains(f.Data)).ToListAsync(ct);
        var res = new List<FeriadoTrab>();
        foreach (var x in esc.Select(e => (e.UsuarioId, e.Nome, e.Cargo, Loja: (Guid?)e.LocalEstoqueId, e.Data))
                     .Concat(marc.Select(m => (m.UsuarioId, m.Nome, m.Cargo, Loja: m.LocalEstoqueId, m.Data)))
                     .GroupBy(x => (x.UsuarioId, x.Data)).Select(g => g.First()))
        {
            if (RhController.EhSocio(x.Cargo)) continue;
            var f = fer.FirstOrDefault(f => f.Data == x.Data && (f.LocalEstoqueId == null || f.LocalEstoqueId == x.Loja));
            if (f is null) continue;
            var c = comp.FirstOrDefault(c => c.UsuarioId == x.UsuarioId && c.Data == x.Data);
            res.Add(new(x.UsuarioId, x.Nome, x.Loja, x.Data, f.Nome, c?.Compensacao, c?.FolgaEm, c?.Observacao));
        }
        return res.OrderBy(r => r.Data).ThenBy(r => r.Nome).ToList();
    }

    public record FeriadoTrab(Guid UsuarioId, string Nome, Guid? LocalEstoqueId, DateTime Data, string Feriado, string? Compensacao, DateTime? FolgaEm, string? Observacao);

    [HttpGet("feriados/trabalhados")]
    public async Task<IActionResult> Trabalhados([FromQuery] Guid empresaId, [FromQuery] int ano, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var l = await CalcularTrabalhados(db, empresaId, new DateTime(ano, 1, 1), new DateTime(ano, 12, 31), ct);
        return Ok(l.Select(x => new { x.UsuarioId, x.Nome, loja = x.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
            data = x.Data.ToString("yyyy-MM-dd"), x.Feriado, x.Compensacao, folgaEm = x.FolgaEm?.ToString("yyyy-MM-dd"), x.Observacao }));
    }

    public record CompensarReq(Guid EmpresaId, Guid UsuarioId, DateTime Data, string Compensacao, DateTime? FolgaEm, string? Observacao);

    [HttpPost("feriados/compensar")]
    public async Task<IActionResult> Compensar([FromBody] CompensarReq r, CancellationToken ct)
    {
        if (r.Compensacao is not ("Dobra" or "Folga")) return BadRequest(new { mensagem = "Escolha pagar em dobro ou folga compensatória." });
        if (r.Compensacao == "Folga" && r.FolgaEm is null) return BadRequest(new { mensagem = "Informe o dia da folga compensatória." });
        if (r.Compensacao == "Folga" && r.FolgaEm!.Value.Date <= r.Data.Date) return BadRequest(new { mensagem = "A folga compensatória precisa ser depois do feriado." });
        var c = await db.FeriadosTrabalhados.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == r.UsuarioId && x.Data == r.Data.Date, ct);
        var folgaAnterior = c?.Compensacao == "Folga" ? c.FolgaEm : null;
        if (c is null) { c = new FeriadoTrabalhado { EmpresaId = r.EmpresaId, UsuarioId = r.UsuarioId, Data = r.Data.Date }; db.FeriadosTrabalhados.Add(c); }
        c.Compensacao = r.Compensacao; c.FolgaEm = r.Compensacao == "Folga" ? r.FolgaEm!.Value.Date : null;
        c.Observacao = string.IsNullOrWhiteSpace(r.Observacao) ? null : r.Observacao.Trim(); c.DefinidoPor = NomeUsuario;

        // Folga compensatória entra na escala
        var u = await db.Usuarios.AsNoTracking().FirstAsync(x => x.Id == r.UsuarioId, ct);
        if (folgaAnterior is DateTime fa && fa != c.FolgaEm)
        {
            var ant = await db.EscalasDia.FirstOrDefaultAsync(e => e.EmpresaId == r.EmpresaId && e.UsuarioId == r.UsuarioId && e.Data == fa, ct);
            if (ant is not null && ant.Tipo == "Folga" && (ant.Observacao ?? "").StartsWith("Compensação")) db.EscalasDia.Remove(ant);
        }
        if (c.FolgaEm is DateTime fe && u.LocalEstoqueId is Guid loja)
        {
            var obs = $"Compensação do feriado {r.Data:dd/MM}";
            var e = await db.EscalasDia.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == r.UsuarioId && x.Data == fe, ct);
            if (e is null) db.EscalasDia.Add(EscalaDia.Criar(r.EmpresaId, loja, r.UsuarioId, fe, "Folga", null, obs));
            else if (e.Tipo is not ("Atestado" or "Falta" or "Ferias")) e.Atualizar(loja, "Folga", null, obs);
        }
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    // ═══════════════ 3) Holerites ═══════════════

    [HttpGet("holerites")]
    public async Task<IActionResult> Holerites([FromQuery] Guid empresaId, [FromQuery] int ano, [FromQuery] int mes, CancellationToken ct)
    {
        var l = await (from h in db.Holerites.AsNoTracking()
                       join u in db.Usuarios.AsNoTracking() on h.UsuarioId equals u.Id
                       where h.EmpresaId == empresaId && h.Ano == ano && h.Mes == mes
                       orderby u.Nome
                       select new { h.Id, h.UsuarioId, u.Nome, h.Tipo, h.ArquivoNome, h.CienteEm, h.CienteIp, h.CriadoEm }).ToListAsync(ct);
        return Ok(l.Select(h => new { h.Id, h.UsuarioId, h.Nome, h.Tipo, h.ArquivoNome,
            cienteEm = h.CienteEm is DateTime c ? RhUtil.ParaBr(c).ToString("dd/MM/yyyy HH:mm") : null, h.CienteIp,
            enviadoEm = RhUtil.ParaBr(h.CriadoEm).ToString("dd/MM/yyyy HH:mm") }));
    }

    [HttpPost("holerites")]
    [RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> EnviarHolerite([FromForm] Guid empresaId, [FromForm] Guid usuarioId, [FromForm] int ano, [FromForm] int mes,
        [FromForm] string tipo, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha o PDF do holerite." });
        if (!arquivo.FileName.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase)) return BadRequest(new { mensagem = "O holerite precisa ser PDF." });
        if (mes is < 1 or > 12) return BadRequest(new { mensagem = "Mês inválido." });
        var nome = $"{Guid.NewGuid():N}.pdf";
        byte[] bytes;
        using (var ms = new MemoryStream()) { await arquivo.CopyToAsync(ms, ct); bytes = ms.ToArray(); }
        await System.IO.File.WriteAllBytesAsync(Path.Combine(Pasta("holerites"), nome), bytes, ct);
        var orig = Path.GetFileName(arquivo.FileName); if (orig.Length > 190) orig = orig[^190..];
        db.Holerites.Add(new Holerite { EmpresaId = empresaId, UsuarioId = usuarioId, Ano = ano, Mes = mes,
            Tipo = string.IsNullOrWhiteSpace(tipo) ? "Mensal" : tipo.Trim(), Arquivo = nome, ArquivoNome = orig, ArquivoHash = RhUtil.Sha(bytes) });
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    // ─── Lote: um PDF único com todas as funcionárias ───

    private static bool Combina(string desc, string tipo)
    {
        var d = HoleriteLeitor.Normalizar(desc);
        var e13 = d.Contains("13") && (d.Contains("SALARIO") || d.Contains("13O")) || d.Contains("DECIMO");
        var seg = d.Contains("2A PARC");
        return tipo switch
        {
            "13º 1ª parcela" => e13 && !seg,
            "13º 2ª parcela" => e13 && seg,
            "Férias" => d.Contains("FERIAS"),
            "Rescisão" => d.Contains("RESCIS") && !d.StartsWith("FGTS"),
            "Adiantamento" => !e13 && d.Contains("ADIANT"),
            _ => d.StartsWith("SALARIO") && !d.Contains("RESCIS"),
        };
    }

    /// <summary>Lê o PDF único e devolve a prévia (não grava nada).</summary>
    [HttpPost("holerites/lote/analisar")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> AnalisarLote([FromForm] Guid empresaId, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha o PDF." });
        byte[] bytes;
        using (var ms = new MemoryStream()) { await arquivo.CopyToAsync(ms, ct); bytes = ms.ToArray(); }
        List<HoleriteLeitor.Pagina> pags;
        try { pags = await HoleriteLeitor.LerPaginas(bytes, ct); }
        catch (InvalidOperationException e) { return BadRequest(new { mensagem = e.Message }); }
        catch (Exception e) when (e is not OperationCanceledException) { return BadRequest(new { mensagem = "Não consegui abrir o PDF. Confira se o arquivo não está com senha ou corrompido." }); }

        var pessoas = await Clt(empresaId, false, ct);
        var nomes = pessoas.Select(p => p.Nome).ToList();
        var lidas = pags.Select(p => (p.Numero, D: HoleriteLeitor.Interpretar(p.Texto), I: HoleriteLeitor.AcharNome(p.Texto, nomes))).ToList();
        // Tipo e competência do arquivo = o que mais aparece
        var tipo = lidas.GroupBy(x => x.D.Tipo).OrderByDescending(g => g.Count()).First().Key;
        var comp = lidas.Where(x => x.D.Ano != null).GroupBy(x => (x.D.Ano, x.D.Mes)).OrderByDescending(g => g.Count()).Select(g => g.Key).FirstOrDefault();
        var linhas = new List<object>();
        for (var i = 0; i < lidas.Count; i++)
        {
            var x = lidas[i]; var paginas = new List<int> { x.Numero }; var d = x.D;
            while (x.I >= 0 && i + 1 < lidas.Count && lidas[i + 1].I == x.I)   // holerite com mais de uma página
            {
                i++; paginas.Add(lidas[i].Numero);
                // dois totais diferentes para a mesma pessoa: não dá para saber qual vale
                d = d.Liquido is null ? lidas[i].D : lidas[i].D.Liquido is null || lidas[i].D.Liquido == d.Liquido ? d : d with { Confiavel = false };
            }
            linhas.Add(new { paginas, usuarioId = x.I >= 0 ? pessoas[x.I].Id : (Guid?)null, d.Vencimentos, d.Descontos, d.Liquido, d.Confiavel,
                divergente = d.Tipo != tipo || (d.Ano != null && (d.Ano, d.Mes) != comp) });
        }
        return Ok(new { tipo, ano = comp.Ano, mes = comp.Mes, ocr = pags.Any(p => p.Ocr), totalPaginas = pags.Count, linhas });
    }

    /// <summary>Contas das colaboradoras que podem corresponder ao holerite (para atualizar o valor) e holerites já publicados.</summary>
    [HttpGet("holerites/lote/contas")]
    public async Task<IActionResult> ContasDoLote([FromQuery] Guid empresaId, [FromQuery] int ano, [FromQuery] int mes, [FromQuery] string tipo, CancellationToken ct)
    {
        if (mes is < 1 or > 12 || ano is < 2000 or > 2100) return BadRequest(new { mensagem = "Competência inválida." });
        var m0 = new DateTime(ano, mes, 1);
        // Salário de um mês vence no mês seguinte ("Salário 01/2027" = folha de 12/2026); os demais, no próprio mês
        var (ini, fim) = tipo == "Mensal" ? (m0.AddMonths(1), m0.AddMonths(2)) : tipo.StartsWith("13º") ? (new DateTime(ano, 1, 1), new DateTime(ano + 1, 1, 1)) : (m0, m0.AddMonths(2));
        var contas = (await db.LancamentosFinanceiros.AsNoTracking()
                .Where(l => l.EmpresaId == empresaId && l.Tipo == TipoLancamento.ContaPagar && l.ColaboradorId != null && l.Status != StatusLancamento.Cancelado
                    && l.DataVencimento >= ini && l.DataVencimento < fim).OrderBy(l => l.DataVencimento).ToListAsync(ct))
            .Where(l => Combina(l.Descricao, tipo))
            .Select(l => new { l.Id, usuarioId = l.ColaboradorId, l.Descricao, valor = l.ValorOriginal, vencimento = l.DataVencimento.ToString("yyyy-MM-dd"), aberta = l.Status == StatusLancamento.EmAberto });
        var publicados = await db.Holerites.AsNoTracking().Where(h => h.EmpresaId == empresaId && h.Ano == ano && h.Mes == mes && h.Tipo == tipo)
            .Select(h => new { h.UsuarioId, ciente = h.CienteEm != null }).ToListAsync(ct);
        return Ok(new { contas, publicados });
    }

    /// <summary>Acao: "atualizar" (ContaId), "criar" ou "nada". Publicar = colocar o holerite no Meu RH.</summary>
    public record ItemLote(List<int> Paginas, Guid UsuarioId, decimal? Liquido, string Acao, Guid? ContaId, bool Publicar);

    [HttpPost("holerites/lote/confirmar")]
    [RequestSizeLimit(20_000_000)]
    public async Task<IActionResult> ConfirmarLote([FromForm] Guid empresaId, [FromForm] int ano, [FromForm] int mes, [FromForm] string tipo,
        [FromForm] DateTime? vencimento, [FromForm] string itens, IFormFile? arquivo, CancellationToken ct)
    {
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha o PDF." });
        if (mes is < 1 or > 12 || ano is < 2000 or > 2100) return BadRequest(new { mensagem = "Competência inválida." });
        if (tipo is not ("Mensal" or "Adiantamento" or "13º 1ª parcela" or "13º 2ª parcela" or "Férias" or "Rescisão")) return BadRequest(new { mensagem = "Tipo inválido." });
        List<ItemLote>? l;
        try { l = JsonSerializer.Deserialize<List<ItemLote>>(itens, new JsonSerializerOptions(JsonSerializerDefaults.Web)); } catch (JsonException) { l = null; }
        if (l is null || l.Count == 0) return BadRequest(new { mensagem = "Nenhum holerite para publicar." });
        if (l.Any(i => i.Paginas is null || i.Paginas.Count == 0) || l.SelectMany(i => i.Paginas).GroupBy(p => p).Any(g => g.Count() > 1)) return BadRequest(new { mensagem = "Página repetida ou inválida." });
        var pessoas = (await Clt(empresaId, false, ct)).ToDictionary(p => p.Id);
        if (l.Any(i => !pessoas.ContainsKey(i.UsuarioId))) return BadRequest(new { mensagem = "Funcionária inválida." });
        var comConta = l.Where(i => i.Acao is "criar" or "atualizar").ToList();
        if (comConta.Any(i => i.Liquido is null or <= 0)) return BadRequest(new { mensagem = "Há conta sem valor líquido. Preencha o valor ou marque \"Não mexer\"." });
        if (comConta.GroupBy(i => i.UsuarioId).Any(g => g.Count() > 1)) return BadRequest(new { mensagem = "A mesma funcionária tem duas linhas com conta a pagar. Deixe só uma." });
        if (comConta.Any(i => i.Acao == "criar") && vencimento is null) return BadRequest(new { mensagem = "Informe o vencimento das contas novas." });

        byte[] bytes;
        using (var ms = new MemoryStream()) { await arquivo.CopyToAsync(ms, ct); bytes = ms.ToArray(); }
        var gravados = new List<string>(); var substituidos = new List<string>();
        int publicados = 0, criadas = 0, atualizadas = 0, canceladas = 0;
        try
        {
            using var origem = PdfSharp.Pdf.IO.PdfReader.Open(new MemoryStream(bytes), PdfSharp.Pdf.IO.PdfDocumentOpenMode.Import);
            if (l.SelectMany(i => i.Paginas).Any(p => p < 1 || p > origem.PageCount)) return BadRequest(new { mensagem = "Página inexistente no PDF." });
            foreach (var g in l.Where(i => i.Publicar).GroupBy(i => i.UsuarioId))
            {
                using var doc = new PdfSharp.Pdf.PdfDocument();
                foreach (var p in g.SelectMany(i => i.Paginas).Order()) doc.AddPage(origem.Pages[p - 1]);
                using var ms = new MemoryStream(); doc.Save(ms, false); var b = ms.ToArray();
                var nome = $"{Guid.NewGuid():N}.pdf"; var cam = Path.Combine(Pasta("holerites"), nome);
                await System.IO.File.WriteAllBytesAsync(cam, b, ct); gravados.Add(cam);
                // Reenvio: troca o que ela ainda não confirmou (o confirmado fica guardado)
                var ant = await db.Holerites.Where(h => h.EmpresaId == empresaId && h.UsuarioId == g.Key && h.Ano == ano && h.Mes == mes && h.Tipo == tipo && h.CienteEm == null).ToListAsync(ct);
                substituidos.AddRange(ant.Select(h => Path.Combine(Pasta("holerites"), h.Arquivo))); db.Holerites.RemoveRange(ant);
                var orig = $"{tipo} {mes:00}-{ano} - {pessoas[g.Key].Nome}"; if (orig.Length > 180) orig = orig[..180];
                db.Holerites.Add(new Holerite { EmpresaId = empresaId, UsuarioId = g.Key, Ano = ano, Mes = mes, Tipo = tipo, Arquivo = nome, ArquivoNome = orig + ".pdf", ArquivoHash = RhUtil.Sha(b) });
                publicados++;
            }
            foreach (var i in comConta)
            {
                var c = pessoas[i.UsuarioId]; var valor = RhUtil.R(i.Liquido!.Value);
                if (i.Acao == "atualizar")
                {
                    var lf = await db.LancamentosFinanceiros.FirstOrDefaultAsync(x => x.Id == i.ContaId && x.EmpresaId == empresaId && x.ColaboradorId == i.UsuarioId
                        && x.Tipo == TipoLancamento.ContaPagar && x.Status == StatusLancamento.EmAberto, ct);
                    if (lf is null) { Limpar(gravados); return BadRequest(new { mensagem = $"A conta de {c.Nome} não está mais em aberto. Leia o PDF de novo." }); }
                    if (lf.ValorOriginal != valor)
                    {
                        var obs = $"Valor do holerite {mes:00}/{ano} (antes R$ {lf.ValorOriginal:N2}). {lf.Observacao}".Trim();
                        lf.Editar(lf.Descricao, valor, lf.DataVencimento, obs.Length > 480 ? obs[..480] : obs); atualizadas++;
                    }
                    continue;
                }
                var venc = vencimento!.Value.Date;
                var desc = tipo switch
                {
                    "Mensal" => $"Salário {venc:MM/yyyy} — {c.Nome}",
                    "13º 1ª parcela" or "13º 2ª parcela" => $"{Desc13} {tipo[4..]} {ano} — {c.Nome}",
                    _ => $"{tipo} {mes:00}/{ano} — {c.Nome}",
                };
                if (await db.LancamentosFinanceiros.AnyAsync(x => x.EmpresaId == empresaId && x.ColaboradorId == i.UsuarioId && x.Descricao == desc && x.Status != StatusLancamento.Cancelado, ct))
                { Limpar(gravados); return BadRequest(new { mensagem = $"Já existe a conta \"{desc}\". Leia o PDF de novo." }); }
                var n = LancamentoFinanceiro.Criar(empresaId, TipoLancamento.ContaPagar, desc, valor, venc,
                    documentoOrigem: $"HOLERITE {ano}-{mes:00}", colaboradorId: c.Id, localEstoqueId: c.Loja);
                n.DefinirClassificacao("Pessoas", c.Nome, $"Valor líquido do holerite do contador ({mes:00}/{ano}).");
                db.LancamentosFinanceiros.Add(n); criadas++;
            }
            // Como no lançamento da 2ª parcela: o valor real substitui a provisão de 13º ainda em aberto
            if (tipo == "13º 2ª parcela" && comConta.Count > 0)
                foreach (var pv in await db.LancamentosFinanceiros.Where(x => x.EmpresaId == empresaId && x.Descricao.StartsWith("Provisão 13º salário")
                    && x.Status == StatusLancamento.EmAberto && x.DataVencimento.Year == ano).ToListAsync(ct)) { pv.Cancelar(); canceladas++; }
            await db.SaveChangesAsync(ct);
        }
        catch { Limpar(gravados); throw; }
        Limpar(substituidos);
        return Ok(new { publicados, criadas, atualizadas, provisoesCanceladas = canceladas });

        static void Limpar(List<string> arqs) { foreach (var a in arqs) try { System.IO.File.Delete(a); } catch { /* ignora */ } }
    }

    [HttpDelete("holerites/{id:guid}")]
    public async Task<IActionResult> ExcluirHolerite(Guid id, CancellationToken ct)
    {
        var h = await db.Holerites.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return NoContent();
        if (h.CienteEm is not null) return BadRequest(new { mensagem = "Ela já deu ciência neste holerite; não dá para excluir. Envie um holerite corrigido." });
        try { System.IO.File.Delete(Path.Combine(Pasta("holerites"), h.Arquivo)); } catch { /* ignora */ }
        db.Holerites.Remove(h); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpGet("holerites/{id:guid}/arquivo")]
    public async Task<IActionResult> ArquivoHolerite(Guid id, CancellationToken ct)
    {
        var h = await db.Holerites.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (h is null) return NotFound();
        var c = Path.Combine(Pasta("holerites"), h.Arquivo);
        return System.IO.File.Exists(c) ? PhysicalFile(c, "application/pdf", h.ArquivoNome) : NotFound();
    }

    // ═══════════════ 4) Comunicados ═══════════════

    [HttpGet("comunicados")]
    public async Task<IActionResult> Comunicados([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var clt = await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && u.Ativo && u.Perfil != "Contador")
            .Select(u => new { u.Id, u.Nome, u.LocalEstoqueId, u.Cargo }).ToListAsync(ct);
        var cs = await db.Comunicados.AsNoTracking().Where(c => c.EmpresaId == empresaId).OrderByDescending(c => c.CriadoEm).Take(100).ToListAsync(ct);
        var ids = cs.Select(c => c.Id).ToList();
        var ci = await db.ComunicadosCiencia.AsNoTracking().Where(x => ids.Contains(x.ComunicadoId)).ToListAsync(ct);
        return Ok(cs.Select(c =>
        {
            var publico = clt.Where(u => c.LocalEstoqueId == null || u.LocalEstoqueId == c.LocalEstoqueId).ToList();
            var leram = ci.Where(x => x.ComunicadoId == c.Id).ToList();
            return new
            {
                c.Id, c.Titulo, c.Texto, c.Ativo, c.CriadoPor, c.LocalEstoqueId,
                loja = c.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : "Todas as lojas",
                criadoEm = RhUtil.ParaBr(c.CriadoEm).ToString("dd/MM/yyyy HH:mm"),
                leram = leram.Select(x => new { nome = clt.FirstOrDefault(u => u.Id == x.UsuarioId)?.Nome ?? "(inativa)", em = RhUtil.ParaBr(x.CriadoEm).ToString("dd/MM HH:mm") }),
                faltam = publico.Where(u => !leram.Any(x => x.UsuarioId == u.Id)).Select(u => u.Nome).OrderBy(x => x),
            };
        }));
    }

    public record ComunicadoReq(Guid EmpresaId, string Titulo, string Texto, Guid? LocalEstoqueId);

    [HttpPost("comunicados")]
    public async Task<IActionResult> CriarComunicado([FromBody] ComunicadoReq r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Titulo) || string.IsNullOrWhiteSpace(r.Texto) || r.Texto.Trim().Length < 10)
            return BadRequest(new { mensagem = "Preencha o título e o texto do comunicado." });
        db.Comunicados.Add(new Comunicado { EmpresaId = r.EmpresaId, Titulo = r.Titulo.Trim(), Texto = r.Texto.Trim(), LocalEstoqueId = r.LocalEstoqueId, CriadoPor = NomeUsuario });
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    /// <summary>Arquiva (não apaga — as ciências são prova).</summary>
    [HttpPost("comunicados/{id:guid}/arquivar")]
    public async Task<IActionResult> ArquivarComunicado(Guid id, CancellationToken ct)
    {
        var c = await db.Comunicados.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is not null) { c.Ativo = !c.Ativo; await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    // ═══════════════ 5) Pedidos de férias ═══════════════

    [HttpGet("pedidos-ferias")]
    public async Task<IActionResult> PedidosFerias([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var l = await (from p in db.PedidosFerias.AsNoTracking()
                       join u in db.Usuarios.AsNoTracking() on p.UsuarioId equals u.Id
                       where p.EmpresaId == empresaId
                       orderby p.Status == "Pendente" descending, p.CriadoEm descending
                       select new { p.Id, p.UsuarioId, u.Nome, u.LocalEstoqueId, p.Inicio, p.Dias, p.Abono, p.Observacao, p.Status, p.RespondidoPor, p.Resposta, p.CriadoEm })
            .Take(200).ToListAsync(ct);
        return Ok(l.Select(p => new { p.Id, p.UsuarioId, p.Nome, loja = p.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
            inicio = p.Inicio.ToString("yyyy-MM-dd"), fim = p.Inicio.AddDays(p.Dias - 1).ToString("yyyy-MM-dd"), p.Dias, p.Abono, p.Observacao,
            p.Status, p.RespondidoPor, p.Resposta, pedidoEm = RhUtil.ParaBr(p.CriadoEm).ToString("dd/MM/yyyy HH:mm") }));
    }

    public record ResponderPedidoReq(bool Aprovar, string? Resposta);

    [HttpPost("pedidos-ferias/{id:guid}/responder")]
    public async Task<IActionResult> ResponderPedido(Guid id, [FromBody] ResponderPedidoReq r, CancellationToken ct)
    {
        var p = await db.PedidosFerias.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (p.Status != "Pendente") return BadRequest(new { mensagem = "Esse pedido já foi respondido." });
        if (!r.Aprovar && string.IsNullOrWhiteSpace(r.Resposta)) return BadRequest(new { mensagem = "Explique o motivo da recusa (ela vai ver)." });
        if (r.Aprovar)
        {
            var u = await db.Usuarios.AsNoTracking().FirstAsync(x => x.Id == p.UsuarioId, ct);
            var aq = await PeriodoComSaldo(db, p.UsuarioId, u.DataAdmissao, p.Dias + p.Abono, ct);
            if (aq is null) return BadRequest(new { mensagem = "Ela não tem período aquisitivo com saldo suficiente para esses dias." });
            var res = await new RhController(db).RegistrarFerias(new RhController.FeriasReq(p.EmpresaId, p.UsuarioId, aq.Value, p.Inicio, p.Dias, p.Abono,
                $"Pedido pela colaboradora em {RhUtil.ParaBr(p.CriadoEm):dd/MM/yyyy}", true), ct);
            if (res is BadRequestObjectResult bad) return bad;
        }
        p.Status = r.Aprovar ? "Aprovado" : "Recusado"; p.Resposta = string.IsNullOrWhiteSpace(r.Resposta) ? null : r.Resposta.Trim();
        p.RespondidoPor = NomeUsuario; p.RespondidoEm = DateTime.UtcNow;
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    /// <summary>Período aquisitivo mais antigo (já completo ou o atual, se adiantadas) com saldo para os dias pedidos.</summary>
    public static async Task<DateTime?> PeriodoComSaldo(SistemaDbContext db, Guid usuarioId, DateTime? admissao, int dias, CancellationToken ct)
    {
        if (admissao is null) return null;
        var adm = admissao.Value.Date; var hoje = RhUtil.HojeBr;
        var regs = await db.FeriasColaborador.AsNoTracking().Where(f => f.UsuarioId == usuarioId).ToListAsync(ct);
        for (var k = 0; adm.AddYears(k) <= hoje; k++)
        {
            var ini = adm.AddYears(k);
            var usados = regs.Where(f => f.AquisitivoInicio == ini).Sum(f => f.Dias + f.Abono);
            if (30 - usados >= dias) return ini;
        }
        return null;
    }

    // ═══════════════ 7) Checklist de desligamento ═══════════════

    public static readonly string[] ItensDesligamento =
    [
        "aviso", "exame", "uniforme", "cracha", "chaves", "acessoSistema", "acessoWhatsapp", "pinPonto",
        "espelhoPonto", "esocial", "rescisaoPaga", "guias", "homologacao", "entrevista",
    ];

    [HttpGet("desligamentos")]
    public async Task<IActionResult> Desligamentos([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var cks = await (from c in db.ChecklistsDesligamento.AsNoTracking()
                         join u in db.Usuarios.AsNoTracking() on c.UsuarioId equals u.Id
                         where c.EmpresaId == empresaId
                         orderby c.Concluido, c.DataSaida descending
                         select new { c.Id, c.UsuarioId, u.Nome, u.LocalEstoqueId, u.Ativo, Ck = c }).ToListAsync(ct);
        // Desativadas nos últimos 60 dias sem checklist
        var desde = DateTime.UtcNow.AddDays(-60);
        var dispensadas = await db.FichasColaborador.AsNoTracking().Where(f => f.EmpresaId == empresaId && f.ChecklistDispensadoEm >= desde).Select(f => f.UsuarioId).ToListAsync(ct);
        var sem = (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && !u.Ativo && u.Salario > 0 && u.AtualizadoEm >= desde)
                .Select(u => new { u.Id, u.Nome, u.Cargo, u.AtualizadoEm }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo) && !dispensadas.Contains(u.Id) && !cks.Any(c => c.UsuarioId == u.Id))
            .Select(u => new { usuarioId = u.Id, nome = u.Nome, desativadaEm = RhUtil.ParaBr(u.AtualizadoEm!.Value).ToString("yyyy-MM-dd") });
        var hoje = RhUtil.HojeBr;
        var feriados = await db.Feriados.AsNoTracking().Where(f => f.EmpresaId == empresaId).Select(f => new { f.Data, f.LocalEstoqueId }).ToListAsync(ct);
        var ids = cks.Select(c => c.UsuarioId).ToList();
        var exames = (await db.RegistrosRh.AsNoTracking()
                .Where(r => r.EmpresaId == empresaId && ids.Contains(r.UsuarioId) && r.Tipo == "ASO" && r.Subtipo == ExameDemissionalController.Subtipo && r.Arquivo != null)
                .OrderByDescending(r => r.CriadoEm).Select(r => new { r.Id, r.UsuarioId, r.Data }).ToListAsync(ct))
            .GroupBy(r => r.UsuarioId).ToDictionary(g => g.Key, g => new { g.First().Id, data = g.First().Data.ToString("yyyy-MM-dd") });
        var naEscala = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && ids.Contains(e.UsuarioId) && e.AtestadoArquivo == null)
            .Select(e => new { e.UsuarioId, e.Data }).ToListAsync(ct);
        // Dias em que a loja ficou com menos de 2 pessoas (próximos 45 dias), para quem tem desligamento aberto
        var lojasAbertas = cks.Where(c => !c.Ck.Concluido && c.LocalEstoqueId != null).Select(c => c.LocalEstoqueId!.Value).Distinct().ToList();
        var fimJ = hoje.AddDays(45);
        var saidas = cks.ToDictionary(c => c.UsuarioId, c => c.Ck.DataSaida);
        var trab = (await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && lojasAbertas.Contains(e.LocalEstoqueId) && e.Data >= hoje && e.Data <= fimJ)
                .Select(e => new { e.LocalEstoqueId, e.UsuarioId, e.Data, e.Tipo }).ToListAsync(ct))
            .Where(e => !(saidas.TryGetValue(e.UsuarioId, out var s) && e.Data > s)).ToList();
        var poucos = trab.GroupBy(e => new { e.LocalEstoqueId, e.Data })
            .Where(g => !g.Any(x => x.Tipo == "Feriado") && g.Count(x => x.Tipo == "Trabalho") < 2)
            .GroupBy(g => g.Key.LocalEstoqueId).ToDictionary(g => g.Key, g => g.Select(x => x.Key.Data).OrderBy(d => d).Select(d => d.ToString("yyyy-MM-dd")).ToList());
        return Ok(new
        {
            itens = ItensDesligamento,
            feriados = feriados.Select(f => new { data = f.Data.ToString("yyyy-MM-dd"), f.LocalEstoqueId }),
            checklists = cks.Select(c => new { c.Ck.Id, c.UsuarioId, c.Nome, c.Ativo, c.LocalEstoqueId, loja = c.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
                dataComunicacao = c.Ck.DataComunicacao?.ToString("yyyy-MM-dd"), dataSaida = c.Ck.DataSaida.ToString("yyyy-MM-dd"), c.Ck.Aviso, c.Ck.Motivo,
                prazo = DesligamentoService.Prazo(DesligamentoService.InicioPrazo(c.Ck),
                    feriados.Where(f => f.LocalEstoqueId == null || f.LocalEstoqueId == c.LocalEstoqueId).Select(f => f.Data.Date).ToHashSet()).ToString("yyyy-MM-dd"),
                temArquivo = c.Ck.Arquivo != null, c.Ck.ArquivoNome, exame = exames.GetValueOrDefault(c.UsuarioId),
                diasNaEscala = naEscala.Count(e => e.UsuarioId == c.UsuarioId && e.Data > c.Ck.DataSaida),
                diasPoucaGente = !c.Ck.Concluido && c.LocalEstoqueId is Guid l && poucos.TryGetValue(l, out var pg) ? pg : [],
                itens = JsonSerializer.Deserialize<Dictionary<string, bool>>(c.Ck.ItensJson) ?? [], c.Ck.Concluido }),
            semChecklist = sem,
        });
    }

    /// <summary>Tira do aviso "desativadas sem checklist" quem já saiu com tudo resolvido. O cadastro e o histórico ficam.</summary>
    [HttpPost("desligamentos/dispensar/{usuarioId:guid}")]
    public async Task<IActionResult> DispensarChecklist(Guid usuarioId, [FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!await db.Usuarios.AnyAsync(u => u.Id == usuarioId && u.EmpresaId == empresaId && !u.Ativo, ct))
            return BadRequest(new { mensagem = "Só dá para tirar da lista quem já foi desativado." });
        var f = await db.FichasColaborador.FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId, ct);
        if (f is null) { f = FichaColaborador.Criar(empresaId, usuarioId); db.FichasColaborador.Add(f); }
        f.DispensarChecklist();
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public record ChecklistReq(Guid EmpresaId, Guid UsuarioId, DateTime? DataComunicacao, DateTime DataSaida, string? Aviso, string Motivo, Dictionary<string, bool> Itens,
        string? Rg = null, DateTime? DataNascimento = null);
    private static readonly string[] AvisosDesligamento = ["Trabalhado", "Indenizado", "NaoCumprido", "Dispensado", "NaoSeAplica"];

    [HttpPut("desligamentos")]
    public async Task<IActionResult> SalvarChecklist([FromBody] ChecklistReq r, CancellationToken ct)
    {
        if (r.DataComunicacao is not DateTime com) return BadRequest(new { mensagem = "Informe o dia do pedido de demissão ou da dispensa." });
        if (com.Date > RhUtil.HojeBr) return BadRequest(new { mensagem = "O dia do pedido/dispensa não pode ser no futuro." });
        if (r.DataSaida.Date < com.Date) return BadRequest(new { mensagem = "O último dia de trabalho não pode ser antes do pedido/dispensa." });
        if (!AvisosDesligamento.Contains(r.Aviso)) return BadRequest(new { mensagem = "Informe como fica o aviso prévio." });
        if (r.Rg?.Trim().Length > 20) return BadRequest(new { mensagem = "RG inválido." });
        var pessoa = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(u => u.Id == r.UsuarioId && u.EmpresaId == r.EmpresaId, ct);
        if (pessoa is null) return BadRequest(new { mensagem = "Colaboradora não encontrada." });
        if (pessoa.DataAdmissao is DateTime ad && com.Date < ad.Date) return BadRequest(new { mensagem = $"A data é anterior à admissão ({ad:dd/MM/yyyy})." });
        var c = await db.ChecklistsDesligamento.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == r.UsuarioId, ct);
        if (c is null) { c = new ChecklistDesligamento { EmpresaId = r.EmpresaId, UsuarioId = r.UsuarioId }; db.ChecklistsDesligamento.Add(c); }
        var itens = ItensDesligamento.ToDictionary(i => i, i => r.Itens?.GetValueOrDefault(i) ?? false);
        c.DataComunicacao = com.Date; c.Aviso = r.Aviso;
        c.DataSaida = r.DataSaida.Date; c.Motivo = r.Motivo ?? "";
        var (removidos, desativado) = await DesligamentoService.AplicarAsync(db, c, RhUtil.HojeBr, ct);
        itens["acessoSistema"] = desativado;
        c.ItensJson = JsonSerializer.Serialize(itens);
        c.Concluido = itens.Values.All(v => v);
        if (!string.IsNullOrWhiteSpace(r.Rg) || r.DataNascimento is not null)
        {
            var f = await db.FichasColaborador.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == r.UsuarioId, ct);
            if (f is null) { f = FichaColaborador.Criar(r.EmpresaId, r.UsuarioId); db.FichasColaborador.Add(f); }
            f.Identificar(r.Rg, r.DataNascimento);
        }
        await db.SaveChangesAsync(ct);
        return Ok(new { c.Id, c.Concluido, diasRemovidos = removidos, desativado });
    }

    /// <summary>Link (sem login) para a pessoa enviar o exame demissional. Cria o token na primeira vez.</summary>
    [HttpPost("desligamentos/{id:guid}/link-exame")]
    public async Task<IActionResult> LinkExame(Guid id, CancellationToken ct)
    {
        var c = await db.ChecklistsDesligamento.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();
        if (c.ExameToken is null)
        {
            c.ExameToken = Convert.ToHexString(RandomNumberGenerator.GetBytes(24)).ToLowerInvariant();
            await db.SaveChangesAsync(ct);
        }
        return Ok(new { token = c.ExameToken });
    }

    [HttpPost("desligamentos/{id:guid}/arquivo")]
    [RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> ArquivoDesligamento(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        var c = await db.ChecklistsDesligamento.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha o print, foto ou PDF." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (ext is not (".pdf" or ".jpg" or ".jpeg" or ".png" or ".webp")) return BadRequest(new { mensagem = "Envie uma imagem (print ou foto) ou PDF." });
        var nome = $"{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(Pasta("desligamentos"), nome))) await arquivo.CopyToAsync(fs, ct);
        var antigo = c.Arquivo;
        var original = Path.GetFileName(arquivo.FileName);
        c.Arquivo = nome; c.ArquivoNome = original.Length > 200 ? original[^200..] : original;
        await db.SaveChangesAsync(ct);
        if (antigo is not null) try { System.IO.File.Delete(Path.Combine(Pasta("desligamentos"), antigo)); } catch { /* ignora */ }
        return Ok();
    }

    [HttpGet("desligamentos/{id:guid}/arquivo")]
    public async Task<IActionResult> BaixarArquivoDesligamento(Guid id, CancellationToken ct)
    {
        var c = await db.ChecklistsDesligamento.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c?.Arquivo is null) return NotFound();
        var caminho = Path.Combine(Pasta("desligamentos"), c.Arquivo);
        var mime = Path.GetExtension(c.Arquivo) switch { ".pdf" => "application/pdf", ".png" => "image/png", ".webp" => "image/webp", _ => "image/jpeg" };
        return System.IO.File.Exists(caminho) ? PhysicalFile(caminho, mime, c.ArquivoNome) : NotFound();
    }

    [HttpDelete("desligamentos/{id:guid}")]
    public async Task<IActionResult> ExcluirChecklist(Guid id, CancellationToken ct)
    {
        var c = await db.ChecklistsDesligamento.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is not null) { db.ChecklistsDesligamento.Remove(c); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    // ═══════════════ 9) Acidentes de trabalho / CAT ═══════════════

    [HttpGet("acidentes")]
    public async Task<IActionResult> Acidentes([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var l = await (from a in db.AcidentesTrabalho.AsNoTracking()
                       join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                       where a.EmpresaId == empresaId
                       orderby a.DataHora descending
                       select new { a, u.Nome }).ToListAsync(ct);
        return Ok(l.Select(x => new
        {
            x.a.Id, x.a.UsuarioId, x.Nome, dataHora = x.a.DataHora.ToString("yyyy-MM-ddTHH:mm"), x.a.Tipo, x.a.Local, x.a.Descricao, x.a.ParteCorpo,
            x.a.Testemunhas, x.a.Afastamento, x.a.DiasAfastamento, x.a.Obito, x.a.CatNumero, catEmitidaEm = x.a.CatEmitidaEm?.ToString("yyyy-MM-dd"),
            x.a.ArquivoNome, temArquivo = x.a.Arquivo != null,
            prazoCat = (x.a.Obito ? x.a.DataHora.Date : RhUtil.ProximoDiaUtil(x.a.DataHora)).ToString("yyyy-MM-dd"),
        }));
    }

    public record AcidenteReq(Guid EmpresaId, Guid UsuarioId, DateTime DataHora, string Tipo, string Local, string Descricao, string? ParteCorpo,
        string? Testemunhas, bool Afastamento, int? DiasAfastamento, bool Obito, string? CatNumero, DateTime? CatEmitidaEm);

    [HttpPost("acidentes")]
    public async Task<IActionResult> SalvarAcidente([FromQuery] Guid? id, [FromBody] AcidenteReq r, CancellationToken ct)
    {
        if (string.IsNullOrWhiteSpace(r.Descricao) || r.Descricao.Trim().Length < 15) return BadRequest(new { mensagem = "Descreva o que aconteceu (como, onde, o que estava fazendo)." });
        if (string.IsNullOrWhiteSpace(r.Local)) return BadRequest(new { mensagem = "Informe o local do acidente." });
        if (r.DataHora > DateTime.Now.AddHours(1)) return BadRequest(new { mensagem = "A data do acidente está no futuro." });
        AcidenteTrabalho? a = id is Guid g ? await db.AcidentesTrabalho.FirstOrDefaultAsync(x => x.Id == g, ct) : null;
        if (a is null) { a = new AcidenteTrabalho { EmpresaId = r.EmpresaId }; db.AcidentesTrabalho.Add(a); }
        a.UsuarioId = r.UsuarioId; a.DataHora = r.DataHora; a.Tipo = r.Tipo; a.Local = r.Local.Trim(); a.Descricao = r.Descricao.Trim();
        a.ParteCorpo = r.ParteCorpo?.Trim(); a.Testemunhas = r.Testemunhas?.Trim(); a.Afastamento = r.Afastamento;
        a.DiasAfastamento = r.Afastamento ? r.DiasAfastamento : null; a.Obito = r.Obito;
        a.CatNumero = string.IsNullOrWhiteSpace(r.CatNumero) ? null : r.CatNumero.Trim(); a.CatEmitidaEm = r.CatEmitidaEm?.Date;

        await db.SaveChangesAsync(ct);
        return Ok(new { a.Id });
    }

    [HttpPost("acidentes/{id:guid}/arquivo")]
    [RequestSizeLimit(15_000_000)]
    public async Task<IActionResult> ArquivoAcidente(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        var a = await db.AcidentesTrabalho.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha o arquivo da CAT." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (ext is not (".pdf" or ".jpg" or ".jpeg" or ".png")) return BadRequest(new { mensagem = "Envie PDF ou foto." });
        var nome = $"{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(Pasta("acidentes"), nome))) await arquivo.CopyToAsync(fs, ct);
        if (a.Arquivo is not null) try { System.IO.File.Delete(Path.Combine(Pasta("acidentes"), a.Arquivo)); } catch { /* ignora */ }
        a.Arquivo = nome; a.ArquivoNome = Path.GetFileName(arquivo.FileName);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpGet("acidentes/{id:guid}/arquivo")]
    public async Task<IActionResult> BaixarArquivoAcidente(Guid id, CancellationToken ct)
    {
        var a = await db.AcidentesTrabalho.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a?.Arquivo is null) return NotFound();
        var c = Path.Combine(Pasta("acidentes"), a.Arquivo);
        var mime = a.Arquivo.EndsWith(".pdf") ? "application/pdf" : a.Arquivo.EndsWith(".png") ? "image/png" : "image/jpeg";
        return System.IO.File.Exists(c) ? PhysicalFile(c, mime, a.ArquivoNome) : NotFound();
    }

    [HttpDelete("acidentes/{id:guid}")]
    public async Task<IActionResult> ExcluirAcidente(Guid id, CancellationToken ct)
    {
        var a = await db.AcidentesTrabalho.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NoContent();
        if (a.CatNumero is not null) return BadRequest(new { mensagem = "Acidente com CAT emitida não pode ser excluído." });
        db.AcidentesTrabalho.Remove(a); await db.SaveChangesAsync(ct);
        return NoContent();
    }

    // ═══════════════ 8) Indicadores ═══════════════

    /// <summary>Últimos 12 meses por loja: quadro, admissões, desligamentos, rotatividade, absenteísmo, custo de pessoal x faturamento.</summary>
    [HttpGet("indicadores")]
    public async Task<IActionResult> Indicadores([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var lojas = await Lojas(empresaId, ct);
        var hoje = RhUtil.HojeBr;
        var mesFim = new DateTime(hoje.Year, hoje.Month, 1);
        var mesIni = mesFim.AddMonths(-11);
        var pessoas = (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && u.Salario > 0)
                .Select(u => new { u.Id, u.Nome, u.Cargo, u.LocalEstoqueId, u.DataAdmissao, u.Ativo, u.AtualizadoEm, u.Salario }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo) && (localEstoqueId == null || u.LocalEstoqueId == localEstoqueId)).ToList();
        var cks = await db.ChecklistsDesligamento.AsNoTracking().Where(c => c.EmpresaId == empresaId).ToDictionaryAsync(c => c.UsuarioId, c => c.DataSaida, ct);
        var saidas = pessoas.ToDictionary(p => p.Id, p => cks.TryGetValue(p.Id, out var d) ? d
            : (!p.Ativo && p.AtualizadoEm != null ? RhUtil.ParaBr(p.AtualizadoEm.Value).Date : (DateTime?)null));
        var ids = pessoas.Select(p => p.Id).ToList();
        var fimJanela = mesFim.AddMonths(1);
        var esc = await db.EscalasDia.AsNoTracking().Where(e => e.EmpresaId == empresaId && ids.Contains(e.UsuarioId) && e.Data >= mesIni && e.Data < fimJanela
                && (e.Tipo == "Trabalho" || e.Tipo == "Falta" || e.Tipo == "Atestado"))
            .Select(e => new { e.UsuarioId, e.Data, e.Tipo }).ToListAsync(ct);
        var vendas = await db.Vendas.AsNoTracking().Where(v => v.EmpresaId == empresaId && v.Status == StatusVenda.Finalizada && v.DataHora >= mesIni && v.DataHora < fimJanela
                && (localEstoqueId == null || v.LocalEstoqueId == localEstoqueId))
            .GroupBy(v => new { v.DataHora.Year, v.DataHora.Month }).Select(g => new { g.Key.Year, g.Key.Month, Total = g.Sum(v => v.Total) }).ToListAsync(ct);

        var meses = new List<object>();
        for (var m = mesIni; m <= mesFim; m = m.AddMonths(1))
        {
            var fimM = m.AddMonths(1).AddDays(-1);
            bool AtivaEm(DateTime d, Guid id, DateTime? adm) => adm != null && adm.Value.Date <= d && (saidas[id] is not DateTime s || s > d);
            var quadro = pessoas.Count(p => AtivaEm(fimM, p.Id, p.DataAdmissao));
            var adms = pessoas.Count(p => p.DataAdmissao is DateTime a && a >= m && a <= fimM);
            var desl = pessoas.Count(p => saidas[p.Id] is DateTime s && s >= m && s <= fimM);
            var em = esc.Where(e => e.Data >= m && e.Data <= fimM).ToList();
            var faltas = em.Count(e => e.Tipo == "Falta"); var atest = em.Count(e => e.Tipo == "Atestado");
            var previstos = em.Count;
            var folha = pessoas.Where(p => AtivaEm(fimM, p.Id, p.DataAdmissao)).Sum(p => p.Salario ?? 0);
            // custo aproximado: salário + FGTS 8% + provisão de 13º e férias+1/3 (sobre os quais também incide FGTS)
            var custo = RhUtil.R(folha * 1.08m * (1 + 1m / 12 + 4m / 36));
            var fat = vendas.FirstOrDefault(v => v.Year == m.Year && v.Month == m.Month)?.Total ?? 0;
            meses.Add(new
            {
                mes = m.ToString("yyyy-MM"), quadro, admissoes = adms, desligamentos = desl,
                rotatividade = quadro > 0 ? Math.Round((adms + desl) / 2m / quadro * 100, 1) : 0,
                faltas, atestados = atest, diasPrevistos = previstos,
                absenteismo = previstos > 0 ? Math.Round((faltas + atest) * 100m / previstos, 1) : 0,
                custoPessoal = custo, faturamento = fat, custoSobreFaturamento = fat > 0 ? Math.Round(custo / fat * 100, 1) : (decimal?)null,
            });
        }
        var desde90 = hoje.AddDays(-90);
        var ranking = esc.Where(e => e.Data >= desde90 && e.Tipo is "Falta" or "Atestado").GroupBy(e => e.UsuarioId)
            .Select(g => new { nome = pessoas.First(p => p.Id == g.Key).Nome, faltas = g.Count(x => x.Tipo == "Falta"), atestados = g.Count(x => x.Tipo == "Atestado") })
            .OrderByDescending(x => x.faltas + x.atestados).Take(10);
        return Ok(new { meses, ranking, lojas = lojas.Select(l => new { id = l.Key, nome = l.Value }) });
    }
}

/// <summary>Autoatendimento da colaboradora: holerites, comunicados e pedido de férias.</summary>
[ApiController]
[Route("api/meu-rh")]
[Authorize]
public class MeuRhController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private Guid UsuarioId => Guid.TryParse(User.FindFirst("sub")?.Value ?? User.FindFirst(ClaimTypes.NameIdentifier)?.Value, out var id) ? id : Guid.Empty;
    private string? Ip => HttpContext.Connection.RemoteIpAddress?.ToString();
    private static string HashComunicado(Comunicado c) => RhUtil.Sha($"{c.Id}|{c.Titulo}|{c.Texto}");

    [HttpGet]
    public async Task<IActionResult> Resumo([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var uid = UsuarioId;
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uid && x.EmpresaId == empresaId, ct);
        if (u is null) return NotFound();
        var hol = await db.Holerites.AsNoTracking().Where(h => h.EmpresaId == empresaId && h.UsuarioId == uid)
            .OrderByDescending(h => h.Ano).ThenByDescending(h => h.Mes).Take(36)
            .Select(h => new { h.Id, h.Ano, h.Mes, h.Tipo, h.CienteEm }).ToListAsync(ct);
        var com = await Comunicados(empresaId, uid, u.LocalEstoqueId, ct);
        var ped = await db.PedidosFerias.AsNoTracking().Where(p => p.EmpresaId == empresaId && p.UsuarioId == uid).OrderByDescending(p => p.CriadoEm).Take(20)
            .Select(p => new { p.Id, p.Inicio, p.Dias, p.Abono, p.Status, p.Resposta, p.Observacao }).ToListAsync(ct);
        // saldo de férias por período
        var periodos = new List<object>();
        if (u.DataAdmissao is DateTime adm0)
        {
            var adm = adm0.Date; var hoje = RhUtil.HojeBr;
            var regs = await db.FeriasColaborador.AsNoTracking().Where(f => f.UsuarioId == uid).ToListAsync(ct);
            for (var k = 0; adm.AddYears(k) <= hoje; k++)
            {
                var ini = adm.AddYears(k); var fim = adm.AddYears(k + 1).AddDays(-1);
                var usados = regs.Where(f => f.AquisitivoInicio == ini).Sum(f => f.Dias + f.Abono);
                periodos.Add(new { inicio = ini.ToString("yyyy-MM-dd"), fim = fim.ToString("yyyy-MM-dd"), completo = fim < hoje, saldo = 30 - usados,
                    limite = adm.AddYears(k + 2).AddDays(-1).ToString("yyyy-MM-dd") });
            }
        }
        var agendadas = await db.FeriasColaborador.AsNoTracking().Where(f => f.UsuarioId == uid && f.Inicio >= RhUtil.HojeBr.AddDays(-30))
            .OrderBy(f => f.Inicio).Select(f => new { f.Inicio, f.Dias }).ToListAsync(ct);
        return Ok(new
        {
            nome = u.Nome,
            holerites = hol.Select(h => new { h.Id, h.Ano, h.Mes, h.Tipo, cienteEm = h.CienteEm is DateTime c ? RhUtil.ParaBr(c).ToString("dd/MM/yyyy HH:mm") : null }),
            comunicados = com, periodos,
            ferias = agendadas.Select(f => new { inicio = f.Inicio.ToString("yyyy-MM-dd"), fim = f.Inicio.AddDays(f.Dias - 1).ToString("yyyy-MM-dd"), f.Dias }),
            pedidos = ped.Select(p => new { p.Id, inicio = p.Inicio.ToString("yyyy-MM-dd"), fim = p.Inicio.AddDays(p.Dias - 1).ToString("yyyy-MM-dd"), p.Dias, p.Abono, p.Status, p.Resposta, p.Observacao }),
        });
    }

    private async Task<List<object>> Comunicados(Guid empresaId, Guid uid, Guid? loja, CancellationToken ct)
    {
        var cs = await db.Comunicados.AsNoTracking().Where(c => c.EmpresaId == empresaId && c.Ativo && (c.LocalEstoqueId == null || c.LocalEstoqueId == loja))
            .OrderByDescending(c => c.CriadoEm).Take(50).ToListAsync(ct);
        var ids = cs.Select(c => c.Id).ToList();
        var lidos = await db.ComunicadosCiencia.AsNoTracking().Where(x => x.UsuarioId == uid && ids.Contains(x.ComunicadoId)).ToDictionaryAsync(x => x.ComunicadoId, x => x.CriadoEm, ct);
        return cs.Select(c => (object)new { c.Id, c.Titulo, c.Texto, c.CriadoPor, criadoEm = RhUtil.ParaBr(c.CriadoEm).ToString("dd/MM/yyyy"),
            lidoEm = lidos.TryGetValue(c.Id, out var l) ? RhUtil.ParaBr(l).ToString("dd/MM/yyyy HH:mm") : null }).ToList();
    }

    /// <summary>Comunicados ainda sem ciência (para o aviso ao abrir o sistema).</summary>
    [HttpGet("comunicados-pendentes")]
    public async Task<IActionResult> ComunicadosPendentes([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var uid = UsuarioId;
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Id == uid).Select(x => new { x.LocalEstoqueId, x.Perfil, x.CriadoEm }).FirstOrDefaultAsync(ct);
        if (u is null || u.Perfil == "Contador") return Ok(Array.Empty<object>());
        var lidos = db.ComunicadosCiencia.Where(x => x.UsuarioId == uid).Select(x => x.ComunicadoId);
        var l = await db.Comunicados.AsNoTracking().Where(c => c.EmpresaId == empresaId && c.Ativo && (c.LocalEstoqueId == null || c.LocalEstoqueId == u.LocalEstoqueId)
                && !lidos.Contains(c.Id)).OrderBy(c => c.CriadoEm)
            .Select(c => new { c.Id, c.Titulo, c.Texto, c.CriadoPor, c.CriadoEm }).ToListAsync(ct);
        return Ok(l.Select(c => new { c.Id, c.Titulo, c.Texto, c.CriadoPor, criadoEm = RhUtil.ParaBr(c.CriadoEm).ToString("dd/MM/yyyy") }));
    }

    [HttpPost("comunicados/{id:guid}/ciente")]
    public async Task<IActionResult> CienteComunicado(Guid id, CancellationToken ct)
    {
        var uid = UsuarioId;
        var c = await db.Comunicados.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (c is null) return NotFound();
        if (!await db.ComunicadosCiencia.AnyAsync(x => x.ComunicadoId == id && x.UsuarioId == uid, ct))
        {
            db.ComunicadosCiencia.Add(new ComunicadoCiencia { ComunicadoId = id, UsuarioId = uid, TextoHash = HashComunicado(c), Ip = Ip });
            await db.SaveChangesAsync(ct);
        }
        return Ok();
    }

    [HttpGet("holerites/{id:guid}/arquivo")]
    public async Task<IActionResult> Holerite(Guid id, CancellationToken ct)
    {
        var h = await db.Holerites.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == UsuarioId, ct);
        if (h is null) return NotFound();
        var c = Path.Combine(env.ContentRootPath, "App_Data", "holerites", h.Arquivo);
        return System.IO.File.Exists(c) ? PhysicalFile(c, "application/pdf", h.ArquivoNome) : NotFound();
    }

    [HttpPost("holerites/{id:guid}/ciente")]
    public async Task<IActionResult> CienteHolerite(Guid id, CancellationToken ct)
    {
        var h = await db.Holerites.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == UsuarioId, ct);
        if (h is null) return NotFound();
        if (h.CienteEm is null) { h.CienteEm = DateTime.UtcNow; h.CienteIp = Ip; await db.SaveChangesAsync(ct); }
        return Ok();
    }

    public record PedirFeriasReq(Guid EmpresaId, DateTime Inicio, int Dias, int Abono, string? Observacao);

    [HttpPost("ferias")]
    public async Task<IActionResult> PedirFerias([FromBody] PedirFeriasReq r, CancellationToken ct)
    {
        var uid = UsuarioId;
        var u = await db.Usuarios.AsNoTracking().FirstOrDefaultAsync(x => x.Id == uid && x.EmpresaId == r.EmpresaId, ct);
        if (u is null) return NotFound();
        var ini = r.Inicio.Date; var hoje = RhUtil.HojeBr;
        if (r.Dias < 5) return BadRequest(new { mensagem = "Cada período de férias precisa ter pelo menos 5 dias." });
        if (r.Abono is < 0 or > 10) return BadRequest(new { mensagem = "Dá para vender de 0 a 10 dias." });
        if (ini < hoje.AddDays(30)) return BadRequest(new { mensagem = "Peça com pelo menos 30 dias de antecedência (a empresa precisa avisar com 30 dias)." });
        if (ini.DayOfWeek is DayOfWeek.Friday or DayOfWeek.Saturday)
            return BadRequest(new { mensagem = "As férias não podem começar nos 2 dias antes do descanso semanal (sexta ou sábado)." });
        var feriados = await db.Feriados.AsNoTracking().Where(f => f.EmpresaId == r.EmpresaId && (f.LocalEstoqueId == null || f.LocalEstoqueId == u.LocalEstoqueId)
            && f.Data > ini && f.Data <= ini.AddDays(2)).AnyAsync(ct);
        if (feriados) return BadRequest(new { mensagem = "As férias não podem começar nos 2 dias antes de um feriado." });
        if (await RhExtrasController.PeriodoComSaldo(db, uid, u.DataAdmissao, r.Dias + r.Abono, ct) is null)
            return BadRequest(new { mensagem = "Você não tem saldo de férias suficiente para esses dias." });
        if (await db.PedidosFerias.AnyAsync(p => p.UsuarioId == uid && p.Status == "Pendente", ct))
            return BadRequest(new { mensagem = "Você já tem um pedido aguardando resposta." });
        db.PedidosFerias.Add(new PedidoFerias { EmpresaId = r.EmpresaId, UsuarioId = uid, Inicio = ini, Dias = r.Dias, Abono = r.Abono,
            Observacao = string.IsNullOrWhiteSpace(r.Observacao) ? null : r.Observacao.Trim() });
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpDelete("ferias/{id:guid}")]
    public async Task<IActionResult> CancelarPedido(Guid id, CancellationToken ct)
    {
        var p = await db.PedidosFerias.FirstOrDefaultAsync(x => x.Id == id && x.UsuarioId == UsuarioId, ct);
        if (p is null || p.Status != "Pendente") return BadRequest(new { mensagem = "Só dá para cancelar pedido ainda pendente." });
        p.Status = "Cancelado"; await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
