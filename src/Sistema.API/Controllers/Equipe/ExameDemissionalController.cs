using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>
/// Link do exame demissional (sem login): quem saiu já está com o acesso bloqueado, então o token é a credencial.
/// O ASO fica na pasta da pessoa (RegistroRh ASO/Demissional). Fecha quando o gestor marca o exame como conferido.
/// </summary>
[ApiController]
[Route("api/exame-demissional/{token}")]
[AllowAnonymous]
public class ExameDemissionalController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    public const string Subtipo = "Demissional";
    private const int DiasAberto = 60;
    private static readonly Dictionary<string, string> Mimes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
        [".heic"] = "image/heic", [".pdf"] = "application/pdf",
    };

    private Task<ChecklistDesligamento?> Processo(string token, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(token) || token.Length < 40
            ? Task.FromResult<ChecklistDesligamento?>(null)
            : db.ChecklistsDesligamento.AsNoTracking().FirstOrDefaultAsync(x => x.ExameToken == token, ct);

    private static bool Conferido(ChecklistDesligamento c) =>
        c.Concluido || (System.Text.Json.JsonSerializer.Deserialize<Dictionary<string, bool>>(c.ItensJson)?.GetValueOrDefault("exame") ?? false);

    private static bool Vencido(ChecklistDesligamento c) => RhUtil.HojeBr > c.DataSaida.Date.AddDays(DiasAberto);

    [HttpGet]
    public async Task<IActionResult> Obter(string token, CancellationToken ct)
    {
        var c = await Processo(token, ct);
        if (c is null) return NotFound(new { mensagem = "Link inválido." });
        var nome = await db.Usuarios.AsNoTracking().Where(u => u.Id == c.UsuarioId).Select(u => u.Nome).FirstOrDefaultAsync(ct) ?? "";
        var empresa = await db.Empresas.AsNoTracking().Where(x => x.Id == c.EmpresaId).Select(x => x.NomeFantasia).FirstOrDefaultAsync(ct);
        var reg = await db.RegistrosRh.AsNoTracking()
            .Where(r => r.EmpresaId == c.EmpresaId && r.UsuarioId == c.UsuarioId && r.Tipo == "ASO" && r.Subtipo == Subtipo && r.Arquivo != null)
            .OrderByDescending(r => r.CriadoEm).FirstOrDefaultAsync(ct);
        var conferido = Conferido(c);
        return Ok(new
        {
            primeiroNome = nome.Split(' ')[0], empresa, conferido, aberto = !conferido && !Vencido(c),
            enviado = reg is null ? null : new { reg.ArquivoNome, data = reg.Data.ToString("yyyy-MM-dd") },
        });
    }

    /// <summary>Recebe a foto/PDF do ASO. Um novo envio substitui o anterior, até o gestor conferir.</summary>
    [HttpPost]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> Enviar(string token, [FromForm] DateTime? data, IFormFile? arquivo, CancellationToken ct)
    {
        var c = await Processo(token, ct);
        if (c is null) return NotFound(new { mensagem = "Link inválido." });
        if (Conferido(c)) return BadRequest(new { mensagem = "O exame já foi conferido pela empresa." });
        if (Vencido(c)) return BadRequest(new { mensagem = "Este link venceu. Fale com a loja." });
        if (data is not DateTime dia || dia.Date > RhUtil.HojeBr || dia.Date < RhUtil.HojeBr.AddYears(-1))
            return BadRequest(new { mensagem = "Informe o dia em que o exame foi feito." });
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Escolha a foto ou o PDF do exame." });
        if (arquivo.Length > 12_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 12 MB)." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (!Mimes.TryGetValue(ext, out var mime)) return BadRequest(new { mensagem = "Envie foto (JPG/PNG/HEIC) ou PDF." });

        var pasta = Path.Combine(env.ContentRootPath, "App_Data", "rh-pasta");
        Directory.CreateDirectory(pasta);
        var reg = await db.RegistrosRh.Where(r => r.EmpresaId == c.EmpresaId && r.UsuarioId == c.UsuarioId && r.Tipo == "ASO" && r.Subtipo == Subtipo)
            .OrderByDescending(r => r.CriadoEm).FirstOrDefaultAsync(ct);
        var antigo = reg?.Arquivo;
        if (reg is null)
        {
            reg = RegistroRh.Criar(c.EmpresaId, c.UsuarioId, "ASO", Subtipo, dia, null, "Enviado pelo link do desligamento");
            db.RegistrosRh.Add(reg);
        }
        else reg.Atualizar(Subtipo, dia, null, reg.Descricao);
        var nome = $"{reg.Id:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(pasta, nome))) await arquivo.CopyToAsync(fs, ct);
        var orig = Path.GetFileName(arquivo.FileName);
        reg.Anexar(nome, orig.Length > 190 ? orig[^190..] : orig, mime);
        await db.SaveChangesAsync(ct);
        if (antigo is not null) try { System.IO.File.Delete(Path.Combine(pasta, antigo)); } catch (IOException) { /* sobra o arquivo antigo */ }
        return Ok();
    }
}
