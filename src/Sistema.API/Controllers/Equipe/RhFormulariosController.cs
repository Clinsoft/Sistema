using System.Text.Json;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Documentos da empresa (PGR, PCMSO, Regulamento), avaliação de experiência, entrevista de desligamento e pesquisa de clima.</summary>
[ApiController]
[Route("api/rh-form")]
[Authorize]
public class RhFormulariosController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private bool Gestor => User.IsInRole("Administrador") || User.IsInRole("Gerente");
    private Guid UsuarioId => Guid.TryParse(User.FindFirst("sub")?.Value
        ?? User.FindFirst(System.Security.Claims.ClaimTypes.NameIdentifier)?.Value, out var g) ? g : Guid.Empty;
    private string? NomeUsuario => User.FindFirst("nome")?.Value ?? User.FindFirst(System.Security.Claims.ClaimTypes.Name)?.Value;
    private static DateTime Hoje => TimeZoneInfo.ConvertTimeFromUtc(DateTime.UtcNow,
        TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo")).Date;
    private static readonly Dictionary<string, string> Mimes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp", [".pdf"] = "application/pdf",
    };
    private string Pasta()
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "rh-docs");
        Directory.CreateDirectory(p);
        return p;
    }

    // ═══════════════ Documentos da empresa ═══════════════

    [HttpGet("documentos")]
    public async Task<IActionResult> Documentos([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var docs = await db.DocumentosEmpresa.AsNoTracking().Where(d => d.EmpresaId == empresaId).OrderBy(d => d.Tipo).ThenByDescending(d => d.Data).ToListAsync(ct);
        return Ok(docs.Select(d => new
        {
            d.Id, d.Tipo, d.Titulo, data = d.Data.ToString("yyyy-MM-dd"), validade = d.Validade?.ToString("yyyy-MM-dd"),
            d.Responsavel, d.Texto, temArquivo = d.Arquivo != null, d.ArquivoNome,
        }));
    }

    public record DocReq(Guid EmpresaId, string Tipo, string Titulo, DateTime Data, DateTime? Validade, string? Responsavel, string? Texto);

    [HttpPost("documentos")]
    public async Task<IActionResult> CriarDoc([FromBody] DocReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        if (string.IsNullOrWhiteSpace(r.Titulo)) return BadRequest(new { mensagem = "Informe o título." });
        var d = DocumentoEmpresa.Criar(r.EmpresaId, r.Tipo);
        d.Atualizar(r.Titulo.Trim(), r.Data, r.Validade, r.Responsavel?.Trim(), r.Texto);
        db.DocumentosEmpresa.Add(d);
        await db.SaveChangesAsync(ct);
        return Ok(new { d.Id });
    }

    [HttpPut("documentos/{id:guid}")]
    public async Task<IActionResult> AtualizarDoc(Guid id, [FromBody] DocReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var d = await db.DocumentosEmpresa.FirstOrDefaultAsync(x => x.Id == id && x.EmpresaId == r.EmpresaId, ct);
        if (d is null) return NotFound();
        d.Atualizar(r.Titulo.Trim(), r.Data, r.Validade, r.Responsavel?.Trim(), r.Texto);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("documentos/{id:guid}")]
    public async Task<IActionResult> ExcluirDoc(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var d = await db.DocumentosEmpresa.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null) return NoContent();
        if (d.Arquivo is not null) { var c = Path.Combine(Pasta(), d.Arquivo); if (System.IO.File.Exists(c)) System.IO.File.Delete(c); }
        db.DocumentosEmpresa.Remove(d);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("documentos/{id:guid}/arquivo")]
    [RequestSizeLimit(26_000_000)]
    public async Task<IActionResult> AnexarDoc(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var d = await db.DocumentosEmpresa.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Selecione o arquivo." });
        if (arquivo.Length > 25_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 25 MB)." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (!Mimes.TryGetValue(ext, out var mime)) return BadRequest(new { mensagem = "Envie PDF ou foto." });
        var nome = $"{d.Id:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(Pasta(), nome))) await arquivo.CopyToAsync(fs, ct);
        if (d.Arquivo is not null) { var v = Path.Combine(Pasta(), d.Arquivo); if (System.IO.File.Exists(v)) System.IO.File.Delete(v); }
        var orig = Path.GetFileName(arquivo.FileName);
        if (orig.Length > 190) orig = orig[^190..];
        d.Anexar(nome, orig, mime);
        await db.SaveChangesAsync(ct);
        return Ok(new { arquivoNome = orig });
    }

    [HttpGet("documentos/{id:guid}/arquivo")]
    public async Task<IActionResult> BaixarDoc(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var d = await db.DocumentosEmpresa.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (d?.Arquivo is null) return NotFound();
        var c = Path.Combine(Pasta(), d.Arquivo);
        return System.IO.File.Exists(c) ? PhysicalFile(c, d.ArquivoContentType ?? "application/octet-stream", d.ArquivoNome) : NotFound();
    }

    /// <summary>Quem já tem o regulamento interno assinado (registro "Regulamento interno" na pasta).</summary>
    [HttpGet("regulamento/assinaturas")]
    public async Task<IActionResult> AssinaturasRegulamento([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var cols = (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0)
            .OrderBy(u => u.Nome).Select(u => new { u.Id, u.Nome, u.Cpf, u.Cargo }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo)).ToList();
        var ids = cols.Select(c => c.Id).ToList();
        var assin = await db.RegistrosRh.AsNoTracking()
            .Where(r => r.EmpresaId == empresaId && ids.Contains(r.UsuarioId) && r.Tipo == "Documento" && r.Subtipo == "Regulamento interno")
            .GroupBy(r => r.UsuarioId).Select(g => new { g.Key, Data = g.Max(x => x.Data) }).ToDictionaryAsync(x => x.Key, x => x.Data, ct);
        return Ok(cols.Select(c => new { c.Id, c.Nome, c.Cpf, c.Cargo,
            assinadoEm = assin.TryGetValue(c.Id, out var d) ? d.ToString("yyyy-MM-dd") : null }));
    }

    /// <summary>Marca o regulamento como assinado pela colaboradora (cria o registro na pasta dela).</summary>
    [HttpPost("regulamento/assinar")]
    public async Task<IActionResult> MarcarRegulamento([FromBody] MarcarReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        db.RegistrosRh.Add(RegistroRh.Criar(r.EmpresaId, r.UsuarioId, "Documento", "Regulamento interno", r.Data, null, "Ciente e de acordo com o regulamento interno."));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
    public record MarcarReq(Guid EmpresaId, Guid UsuarioId, DateTime Data);

    // ═══════════════ Avaliação de experiência / entrevista de saída ═══════════════

    [HttpGet("formularios")]
    public async Task<IActionResult> Formularios([FromQuery] Guid empresaId, [FromQuery] string tipo, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var q = await (from f in db.FormulariosRh.AsNoTracking()
                       join u in db.Usuarios.AsNoTracking() on f.UsuarioId equals u.Id
                       where f.EmpresaId == empresaId && f.Tipo == tipo
                       orderby f.Data descending
                       select new { f, u.Nome, u.LocalEstoqueId }).ToListAsync(ct);
        return Ok(q.Select(x => new
        {
            x.f.Id, x.f.UsuarioId, nome = x.Nome, loja = x.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
            x.f.Referencia, respostas = JsonSerializer.Deserialize<JsonElement>(x.f.RespostasJson), x.f.Media, x.f.Decisao,
            x.f.Comentario, x.f.PreenchidoPor, data = x.f.Data.ToString("yyyy-MM-dd"),
        }));
    }

    /// <summary>Colaboradoras para os formulários: ativas (experiência) ou desligadas nos últimos 120 dias (saída).</summary>
    [HttpGet("pessoas")]
    public async Task<IActionResult> Pessoas([FromQuery] Guid empresaId, [FromQuery] bool desligadas, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var desde = DateTime.UtcNow.AddDays(-120);
        var us = await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Salario != null && u.Salario > 0
                && (desligadas ? !u.Ativo && u.AtualizadoEm >= desde : u.Ativo))
            .OrderBy(u => u.Nome).Select(u => new { u.Id, u.Nome, u.Cargo, admissao = u.DataAdmissao }).ToListAsync(ct);
        return Ok(us.Where(u => !RhController.EhSocio(u.Cargo))
            .Select(u => new { u.Id, u.Nome, admissao = u.admissao?.ToString("yyyy-MM-dd") }));
    }

    public record FormReq(Guid EmpresaId, string Tipo, Guid UsuarioId, string? Referencia, Dictionary<string, JsonElement> Respostas,
        string? Decisao, string? Comentario, DateTime Data);

    private static decimal? MediaNotas(Dictionary<string, JsonElement> r)
    {
        var notas = r.Values.Where(v => v.ValueKind == JsonValueKind.Number).Select(v => v.GetDecimal()).Where(v => v is >= 1 and <= 5).ToList();
        return notas.Count == 0 ? null : Math.Round(notas.Average(), 2);
    }

    [HttpPost("formularios")]
    public async Task<IActionResult> SalvarForm([FromBody] FormReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        if (r.Tipo is not ("Experiencia" or "Saida")) return BadRequest(new { mensagem = "Tipo inválido." });
        if (r.Tipo == "Experiencia" && string.IsNullOrWhiteSpace(r.Decisao)) return BadRequest(new { mensagem = "Escolha a decisão (prorrogar, efetivar ou encerrar)." });
        var json = JsonSerializer.Serialize(r.Respostas);
        var existente = await db.FormulariosRh.FirstOrDefaultAsync(f => f.EmpresaId == r.EmpresaId && f.Tipo == r.Tipo
            && f.UsuarioId == r.UsuarioId && f.Referencia == r.Referencia, ct);
        if (existente is null)
            db.FormulariosRh.Add(FormularioRh.Criar(r.EmpresaId, r.Tipo, r.UsuarioId, null, null, r.Referencia, json, MediaNotas(r.Respostas),
                r.Decisao, r.Comentario?.Trim(), NomeUsuario, r.Data));
        else existente.Atualizar(json, MediaNotas(r.Respostas), r.Decisao, r.Comentario?.Trim(), r.Data);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("formularios/{id:guid}")]
    public async Task<IActionResult> ExcluirForm(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var f = await db.FormulariosRh.FirstOrDefaultAsync(x => x.Id == id && x.Tipo != "Clima", ct);
        if (f is not null) { db.FormulariosRh.Remove(f); await db.SaveChangesAsync(ct); }
        return NoContent();
    }

    // ═══════════════ Pesquisa de clima (anônima) ═══════════════

    [HttpGet("clima")]
    public async Task<IActionResult> Pesquisas([FromQuery] Guid empresaId, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var ps = await db.PesquisasClima.AsNoTracking().Where(p => p.EmpresaId == empresaId).OrderByDescending(p => p.Inicio).ToListAsync(ct);
        var ids = ps.Select(p => p.Id).ToList();
        var resp = await db.FormulariosRh.AsNoTracking().Where(f => f.Tipo == "Clima" && f.PesquisaId != null && ids.Contains(f.PesquisaId.Value))
            .Select(f => new { f.PesquisaId, f.LocalEstoqueId, f.RespostasJson, f.Media, f.Comentario }).ToListAsync(ct);
        var equipe = (await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0)
            .Select(u => new { u.Cargo, u.LocalEstoqueId }).ToListAsync(ct)).Where(u => !RhController.EhSocio(u.Cargo)).ToList();
        var total = equipe.Count;
        var hoje = Hoje;
        return Ok(ps.Select(p =>
        {
            var rs = resp.Where(r => r.PesquisaId == p.Id).ToList();
            // média por pergunta
            static Dictionary<string, decimal> Medias(IEnumerable<string> jsons) => jsons
                .SelectMany(j => JsonSerializer.Deserialize<Dictionary<string, JsonElement>>(j)!)
                .Where(kv => kv.Value.ValueKind == JsonValueKind.Number)
                .GroupBy(kv => kv.Key).ToDictionary(g => g.Key, g => Math.Round(g.Average(kv => kv.Value.GetDecimal()), 2));
            var porPergunta = Medias(rs.Select(r => r.RespostasJson));
            // Pergunta por loja só quando TODAS as lojas que responderam têm 3+: senão a nota geral menos a da loja
            // visível revelaria as poucas respostas da outra.
            var grupos = rs.GroupBy(r => r.LocalEstoqueId).ToList();
            var abrePorLoja = grupos.Count > 1 && grupos.All(g => g.Count() >= 3);
            // recorte por loja só com 3+ respostas (protege o anonimato)
            var porLoja = grupos.Where(g => g.Count() >= 3)
                .Select(g => new { lojaId = g.Key, loja = g.Key is Guid l && lojas.TryGetValue(l, out var n) ? n : "sem loja", respostas = g.Count(),
                    media = Math.Round(g.Where(x => x.Media != null).Select(x => x.Media!.Value).DefaultIfEmpty(0).Average(), 2),
                    porPergunta = abrePorLoja ? Medias(g.Select(x => x.RespostasJson)) : null }).OrderBy(x => x.loja).ToList();
            return new
            {
                p.Id, p.Titulo, inicio = p.Inicio.ToString("yyyy-MM-dd"), fim = p.Fim.ToString("yyyy-MM-dd"),
                aberta = p.Inicio <= hoje && p.Fim >= hoje, respostas = rs.Count, convidadas = total,
                media = rs.Count == 0 ? (decimal?)null : Math.Round(rs.Where(x => x.Media != null).Select(x => x.Media!.Value).DefaultIfEmpty(0).Average(), 2),
                porPergunta, porLoja, perguntaPorLoja = abrePorLoja,
                // só a contagem (sem nota): quantas pessoas de cada loja já responderam
                participacao = lojas.Keys.Select(id => new { lojaId = id, respostas = rs.Count(r => r.LocalEstoqueId == id),
                    convidadas = equipe.Count(u => u.LocalEstoqueId == id) }),
                comentarios = rs.Count >= 3 ? rs.Where(r => !string.IsNullOrWhiteSpace(r.Comentario)).Select(r => r.Comentario).OrderBy(_ => Guid.NewGuid()).ToList() : [],
            };
        }));
    }

    public record PesquisaReq(Guid EmpresaId, string Titulo, DateTime Inicio, DateTime Fim);

    [HttpPost("clima")]
    public async Task<IActionResult> CriarPesquisa([FromBody] PesquisaReq r, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        if (r.Fim < r.Inicio) return BadRequest(new { mensagem = "O fim precisa ser depois do início." });
        db.PesquisasClima.Add(PesquisaClima.Criar(r.EmpresaId, string.IsNullOrWhiteSpace(r.Titulo) ? "Pesquisa de clima" : r.Titulo.Trim(), r.Inicio, r.Fim));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("clima/{id:guid}/encerrar")]
    public async Task<IActionResult> EncerrarPesquisa(Guid id, CancellationToken ct)
    {
        if (!Gestor) return Forbid();
        var p = await db.PesquisasClima.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        p.Encerrar(Hoje);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    /// <summary>Pesquisa aberta que a colaboradora logada ainda não respondeu.</summary>
    [HttpGet("clima/minha")]
    public async Task<IActionResult> MinhaPesquisa([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var uid = UsuarioId;
        if (uid == Guid.Empty) return Ok(null);
        var u = await db.Usuarios.AsNoTracking().Where(x => x.Id == uid).Select(x => new { x.Salario, x.Cargo }).FirstOrDefaultAsync(ct);
        if (u is null || u.Salario is null or <= 0 || RhController.EhSocio(u.Cargo)) return Ok(null);
        var hoje = Hoje;
        var p = await db.PesquisasClima.AsNoTracking()
            .Where(x => x.EmpresaId == empresaId && x.Inicio <= hoje && x.Fim >= hoje
                && !db.ClimaParticipacoes.Any(c => c.PesquisaId == x.Id && c.UsuarioId == uid))
            .OrderBy(x => x.Fim).FirstOrDefaultAsync(ct);
        return Ok(p is null ? null : new { p.Id, p.Titulo, fim = p.Fim.ToString("yyyy-MM-dd") });
    }

    public record RespostaReq(Guid EmpresaId, Dictionary<string, JsonElement> Respostas, string? Comentario);

    [HttpPost("clima/{id:guid}/responder")]
    public async Task<IActionResult> Responder(Guid id, [FromBody] RespostaReq r, CancellationToken ct)
    {
        var uid = UsuarioId;
        if (uid == Guid.Empty) return Forbid();
        var hoje = Hoje;
        var p = await db.PesquisasClima.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id && x.Inicio <= hoje && x.Fim >= hoje, ct);
        if (p is null) return BadRequest(new { mensagem = "Pesquisa encerrada." });
        if (await db.ClimaParticipacoes.AnyAsync(c => c.PesquisaId == id && c.UsuarioId == uid, ct))
            return BadRequest(new { mensagem = "Você já respondeu esta pesquisa." });
        var loja = await db.Usuarios.AsNoTracking().Where(x => x.Id == uid).Select(x => x.LocalEstoqueId).FirstOrDefaultAsync(ct);
        db.ClimaParticipacoes.Add(ClimaParticipacao.Criar(id, uid, p.Inicio));
        // resposta SEM o usuário (anônima); data = início da pesquisa para não permitir cruzar pelo horário
        db.FormulariosRh.Add(FormularioRh.Criar(p.EmpresaId, "Clima", null, id, loja, null, JsonSerializer.Serialize(r.Respostas),
            MediaNotas(r.Respostas), null, string.IsNullOrWhiteSpace(r.Comentario) ? null : r.Comentario.Trim()[..Math.Min(r.Comentario.Trim().Length, 2000)],
            null, p.Inicio));
        await db.SaveChangesAsync(ct);
        return NoContent();
    }
}
