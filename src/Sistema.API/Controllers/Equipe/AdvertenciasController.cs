using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Controle de advertências / medidas disciplinares (verbal, escrita, suspensão).</summary>
[ApiController]
[Route("api/advertencias")]
[Authorize(Roles = "Administrador,Gerente")]
public class AdvertenciasController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private static readonly string[] Tipos = ["Verbal", "Escrita", "Suspensao"];
    private static readonly Dictionary<string, string> Mimes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
        [".heic"] = "image/heic", [".pdf"] = "application/pdf",
    };

    private string Pasta()
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "advertencias");
        Directory.CreateDirectory(p);
        return p;
    }

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, [FromQuery] Guid? usuarioId, CancellationToken ct)
    {
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var q = from a in db.Advertencias.AsNoTracking()
                join u in db.Usuarios.AsNoTracking() on a.UsuarioId equals u.Id
                where a.EmpresaId == empresaId && (usuarioId == null || a.UsuarioId == usuarioId)
                orderby a.Data descending
                select new { a, u.Nome, u.Cpf, u.Cargo, u.LocalEstoqueId, u.Ativo };
        var lista = await q.ToListAsync(ct);
        var umAno = DateTime.Today.AddYears(-1);
        return Ok(lista.Select(x => new
        {
            x.a.Id, x.a.UsuarioId, nome = x.Nome, cpf = x.Cpf, cargo = x.Cargo, ativo = x.Ativo,
            loja = x.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
            data = x.a.Data.ToString("yyyy-MM-dd"), dataFato = x.a.DataFato?.ToString("yyyy-MM-dd"),
            x.a.Tipo, x.a.DiasSuspensao, x.a.Motivo, x.a.Descricao, x.a.Testemunhas, x.a.AplicadaPor, x.a.RecusouAssinar,
            assinada = x.a.ArquivoAssinado != null, x.a.ArquivoNome,
            // quantas medidas a mesma pessoa recebeu nos 12 meses anteriores a esta (gradação)
            anteriores12m = lista.Count(o => o.a.UsuarioId == x.a.UsuarioId && o.a.Id != x.a.Id
                && o.a.Data <= x.a.Data && o.a.Data >= x.a.Data.AddYears(-1)),
            recente = x.a.Data >= umAno,
        }));
    }

    public record Req(Guid EmpresaId, Guid UsuarioId, DateTime Data, DateTime? DataFato, string Tipo, int DiasSuspensao,
        string Motivo, string Descricao, string? Testemunhas, bool RecusouAssinar);

    private static string? Validar(Req r)
    {
        if (!Tipos.Contains(r.Tipo)) return "Tipo inválido.";
        if (string.IsNullOrWhiteSpace(r.Motivo)) return "Informe o motivo.";
        if (string.IsNullOrWhiteSpace(r.Descricao) || r.Descricao.Trim().Length < 15) return "Descreva o fato com detalhes (o que, quando, onde).";
        if (r.Tipo == "Suspensao" && r.DiasSuspensao is < 1 or > 30) return "Suspensão: de 1 a 30 dias (acima de 30 dias configura rescisão — art. 474 CLT).";
        if (r.DataFato is DateTime f && (r.Data.Date - f.Date).TotalDays > 30)
            return "O fato aconteceu há mais de 30 dias — a punição precisa ser imediata, senão é considerada perdão tácito.";
        return null;
    }

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] Req r, CancellationToken ct)
    {
        if (Validar(r) is string erro) return BadRequest(new { mensagem = erro });
        var aplicador = User.FindFirst("nome")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
        var a = Advertencia.Criar(r.EmpresaId, r.UsuarioId, r.Data, r.DataFato, r.Tipo, r.DiasSuspensao, r.Motivo.Trim(),
            r.Descricao.Trim(), string.IsNullOrWhiteSpace(r.Testemunhas) ? null : r.Testemunhas.Trim(), aplicador);
        if (r.RecusouAssinar) a.Atualizar(a.Data, a.DataFato, a.Tipo, a.DiasSuspensao, a.Motivo, a.Descricao, a.Testemunhas, true);
        db.Advertencias.Add(a);
        await db.SaveChangesAsync(ct);
        return Ok(new { a.Id });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, [FromBody] Req r, CancellationToken ct)
    {
        if (Validar(r) is string erro) return BadRequest(new { mensagem = erro });
        var a = await db.Advertencias.FirstOrDefaultAsync(x => x.Id == id && x.EmpresaId == r.EmpresaId, ct);
        if (a is null) return NotFound();
        a.Atualizar(r.Data, r.DataFato, r.Tipo, r.DiasSuspensao, r.Motivo.Trim(), r.Descricao.Trim(),
            string.IsNullOrWhiteSpace(r.Testemunhas) ? null : r.Testemunhas.Trim(), r.RecusouAssinar);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        var a = await db.Advertencias.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NoContent();
        if (a.ArquivoAssinado is not null)
        {
            var c = Path.Combine(Pasta(), a.ArquivoAssinado);
            if (System.IO.File.Exists(c)) System.IO.File.Delete(c);
        }
        db.Advertencias.Remove(a);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Anexa a via assinada (foto/PDF).</summary>
    [HttpPost("{id:guid}/assinada")]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> Anexar(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        var a = await db.Advertencias.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Selecione o arquivo." });
        if (arquivo.Length > 12_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 12 MB)." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (!Mimes.TryGetValue(ext, out var mime)) return BadRequest(new { mensagem = "Envie foto (JPG/PNG/HEIC) ou PDF." });
        var nome = $"{a.Id:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(Pasta(), nome))) await arquivo.CopyToAsync(fs, ct);
        if (a.ArquivoAssinado is not null)
        {
            var velho = Path.Combine(Pasta(), a.ArquivoAssinado);
            if (System.IO.File.Exists(velho)) System.IO.File.Delete(velho);
        }
        var orig = Path.GetFileName(arquivo.FileName);
        if (orig.Length > 190) orig = orig[^190..];
        a.AnexarAssinada(nome, orig, mime);
        await db.SaveChangesAsync(ct);
        return Ok(new { arquivoNome = orig });
    }

    [HttpGet("{id:guid}/assinada")]
    public async Task<IActionResult> Baixar(Guid id, CancellationToken ct)
    {
        var a = await db.Advertencias.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (a?.ArquivoAssinado is null) return NotFound();
        var c = Path.Combine(Pasta(), a.ArquivoAssinado);
        if (!System.IO.File.Exists(c)) return NotFound();
        return PhysicalFile(c, a.ArquivoContentType ?? "application/octet-stream", a.ArquivoNome);
    }

    [HttpGet("colaboradores")]
    public async Task<IActionResult> Colaboradores([FromQuery] Guid empresaId, CancellationToken ct)
        => Ok((await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0)
            .OrderBy(u => u.Nome).Select(u => new { u.Id, u.Nome, u.Cargo }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo)).Select(u => new { u.Id, u.Nome }));

    /// <summary>Dados da empresa para imprimir o documento.</summary>
    [HttpGet("empresa")]
    public async Task<IActionResult> Empresa([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var e = await db.Empresas.AsNoTracking().Where(x => x.Id == empresaId)
            .Select(x => new { x.RazaoSocial, x.NomeFantasia, x.Cnpj }).FirstOrDefaultAsync(ct);
        return e is null ? NotFound() : Ok(e);
    }
}
