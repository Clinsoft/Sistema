using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Pasta da colaboradora (ASO, documentos, entregas, treinamentos), ficha (nascimento/VT) e vale-transporte do mês.</summary>
[ApiController]
[Route("api/rh-pasta")]
[Authorize(Roles = "Administrador,Gerente")]
public class PastaRhController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private static readonly string[] Tipos = ["ASO", "Documento", "Entrega", "Treinamento"];
    private static readonly Dictionary<string, string> Mimes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
        [".heic"] = "image/heic", [".pdf"] = "application/pdf",
    };

    private string Pasta()
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "rh-pasta");
        Directory.CreateDirectory(p);
        return p;
    }

    [HttpGet("colaboradores")]
    public async Task<IActionResult> Colaboradores([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var us = (await db.Usuarios.AsNoTracking()
            .Where(u => u.EmpresaId == empresaId && u.Ativo && u.Salario != null && u.Salario > 0).OrderBy(u => u.Nome)
            .Select(u => new { u.Id, u.Nome, u.Cpf, u.Cargo, u.LocalEstoqueId, u.DataAdmissao, u.Salario }).ToListAsync(ct))
            .Where(u => !RhController.EhSocio(u.Cargo)).ToList();
        return Ok(us.Select(u => new
        {
            u.Id, u.Nome, u.Cpf, u.Cargo, u.Salario, admissao = u.DataAdmissao?.ToString("yyyy-MM-dd"),
            loja = u.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
        }));
    }

    [HttpGet("{usuarioId:guid}")]
    public async Task<IActionResult> Obter(Guid usuarioId, [FromQuery] Guid empresaId, CancellationToken ct)
    {
        var f = await db.FichasColaborador.AsNoTracking().FirstOrDefaultAsync(x => x.EmpresaId == empresaId && x.UsuarioId == usuarioId, ct);
        var regs = await db.RegistrosRh.AsNoTracking().Where(r => r.EmpresaId == empresaId && r.UsuarioId == usuarioId)
            .OrderByDescending(r => r.Data).ToListAsync(ct);
        var (admissao, nascimento) = await DaAdmissao(usuarioId, empresaId, ct);
        return Ok(new
        {
            admissao,
            ficha = new
            {
                dataNascimento = f?.DataNascimento?.ToString("yyyy-MM-dd") ?? nascimento, usaValeTransporte = f?.UsaValeTransporte ?? false,
                valeTransporteDia = f?.ValeTransporteDia ?? 0,
            },
            registros = regs.Select(r => new
            {
                r.Id, r.Tipo, r.Subtipo, data = r.Data.ToString("yyyy-MM-dd"), validade = r.Validade?.ToString("yyyy-MM-dd"),
                r.Descricao, temArquivo = r.Arquivo != null, r.ArquivoNome,
            }),
        });
    }

    /// <summary>Documentos do processo de admissão concluído (mesmo CPF): o que foi aceito no link e os arquivos enviados.
    /// Só leitura: os originais continuam na admissão.</summary>
    private async Task<(object? Admissao, string? Nascimento)> DaAdmissao(Guid usuarioId, Guid empresaId, CancellationToken ct)
    {
        static string So(string? s) => new((s ?? "").Where(char.IsDigit).ToArray());
        var cpf = So(await db.Usuarios.AsNoTracking().Where(u => u.Id == usuarioId && u.EmpresaId == empresaId).Select(u => u.Cpf).FirstOrDefaultAsync(ct));
        if (cpf.Length != 11) return (null, null);
        var id = (await db.AdmissoesProcesso.AsNoTracking()
                .Where(x => x.EmpresaId == empresaId && x.Etapa == AdmissaoProcesso.EtConcluido)
                .OrderByDescending(x => x.FinalizadoEm).Select(x => new { x.Id, x.Cpf }).ToListAsync(ct))
            .FirstOrDefault(x => So(x.Cpf) == cpf)?.Id;
        if (id is null) return (null, null);
        var p = await db.AdmissoesProcesso.AsNoTracking().FirstAsync(x => x.Id == id, ct);
        var arquivos = await db.AdmissoesDocumento.AsNoTracking().Where(d => d.ProcessoId == p.Id).OrderBy(d => d.Tipo)
            .Select(d => new { d.Id, d.Tipo, d.NomeOriginal, aso = d.Tipo == "ASO (exame admissional)" }).ToListAsync(ct);
        var docs = await AdmissaoTextos.Documentos(db, p, ct);
        string? nasc = null;
        try
        {
            using var j = System.Text.Json.JsonDocument.Parse(p.DadosJson ?? "{}");
            if (j.RootElement.TryGetProperty("dataNascimento", out var v) && DateTime.TryParse(v.GetString(), out var dn)) nasc = dn.ToString("yyyy-MM-dd");
        }
        catch (Exception e) when (e is System.Text.Json.JsonException or InvalidOperationException) { /* sem nascimento */ }
        return (new
        {
            p.Id, aceitoEm = p.TermosAceitosEm is DateTime a ? RhUtil.ParaBr(a).ToString("yyyy-MM-dd") : null, valeTransporte = p.OpcaoValeTransporte,
            exameData = p.ExameData?.ToString("yyyy-MM-dd"),
            aceitos = p.TermosTexto is null ? [] : docs.Where(d => d.Digital).Select(d => d.Titulo).ToList(),
            // O Anexo IV (premiação) fica fora: vale o regulamento aceito todo mês no sistema.
            imprimir = docs.Where(d => !d.Digital && d.Chave != "anexo4").Select(d => new { d.Chave, d.Titulo }), arquivos,
        }, nasc);
    }

    public record FichaReq(Guid EmpresaId, DateTime? DataNascimento, bool UsaValeTransporte, decimal ValeTransporteDia);

    [HttpPut("{usuarioId:guid}/ficha")]
    public async Task<IActionResult> SalvarFicha(Guid usuarioId, [FromBody] FichaReq r, CancellationToken ct)
    {
        if (r.ValeTransporteDia is < 0 or > 500) return BadRequest(new { mensagem = "Valor diário do VT inválido." });
        var f = await db.FichasColaborador.FirstOrDefaultAsync(x => x.EmpresaId == r.EmpresaId && x.UsuarioId == usuarioId, ct);
        if (f is null) { f = FichaColaborador.Criar(r.EmpresaId, usuarioId); db.FichasColaborador.Add(f); }
        f.Atualizar(r.DataNascimento, r.UsaValeTransporte, r.ValeTransporteDia);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    public record RegReq(Guid EmpresaId, Guid UsuarioId, string Tipo, string Subtipo, DateTime Data, DateTime? Validade, string? Descricao);

    [HttpPost("registros")]
    public async Task<IActionResult> Criar([FromBody] RegReq r, CancellationToken ct)
    {
        if (!Tipos.Contains(r.Tipo)) return BadRequest(new { mensagem = "Tipo inválido." });
        if (string.IsNullOrWhiteSpace(r.Subtipo)) return BadRequest(new { mensagem = "Informe o tipo/nome." });
        var reg = RegistroRh.Criar(r.EmpresaId, r.UsuarioId, r.Tipo, r.Subtipo.Trim(), r.Data, r.Validade,
            string.IsNullOrWhiteSpace(r.Descricao) ? null : r.Descricao.Trim());
        db.RegistrosRh.Add(reg);
        await db.SaveChangesAsync(ct);
        return Ok(new { reg.Id });
    }

    [HttpPut("registros/{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, [FromBody] RegReq r, CancellationToken ct)
    {
        var reg = await db.RegistrosRh.FirstOrDefaultAsync(x => x.Id == id && x.EmpresaId == r.EmpresaId, ct);
        if (reg is null) return NotFound();
        if (string.IsNullOrWhiteSpace(r.Subtipo)) return BadRequest(new { mensagem = "Informe o tipo/nome." });
        reg.Atualizar(r.Subtipo.Trim(), r.Data, r.Validade, string.IsNullOrWhiteSpace(r.Descricao) ? null : r.Descricao.Trim());
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpDelete("registros/{id:guid}")]
    public async Task<IActionResult> Excluir(Guid id, CancellationToken ct)
    {
        var reg = await db.RegistrosRh.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (reg is null) return NoContent();
        if (reg.Arquivo is not null)
        {
            var c = Path.Combine(Pasta(), reg.Arquivo);
            if (System.IO.File.Exists(c)) System.IO.File.Delete(c);
        }
        db.RegistrosRh.Remove(reg);
        await db.SaveChangesAsync(ct);
        return NoContent();
    }

    [HttpPost("registros/{id:guid}/arquivo")]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> Anexar(Guid id, IFormFile? arquivo, CancellationToken ct)
    {
        var reg = await db.RegistrosRh.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (reg is null) return NotFound();
        if (arquivo is null || arquivo.Length == 0) return BadRequest(new { mensagem = "Selecione o arquivo." });
        if (arquivo.Length > 12_000_000) return BadRequest(new { mensagem = "Arquivo muito grande (máx. 12 MB)." });
        var ext = Path.GetExtension(arquivo.FileName).ToLowerInvariant();
        if (!Mimes.TryGetValue(ext, out var mime)) return BadRequest(new { mensagem = "Envie foto (JPG/PNG/HEIC) ou PDF." });
        var nome = $"{reg.Id:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = System.IO.File.Create(Path.Combine(Pasta(), nome))) await arquivo.CopyToAsync(fs, ct);
        if (reg.Arquivo is not null)
        {
            var velho = Path.Combine(Pasta(), reg.Arquivo);
            if (System.IO.File.Exists(velho)) System.IO.File.Delete(velho);
        }
        var orig = Path.GetFileName(arquivo.FileName);
        if (orig.Length > 190) orig = orig[^190..];
        reg.Anexar(nome, orig, mime);
        await db.SaveChangesAsync(ct);
        return Ok(new { arquivoNome = orig });
    }

    [HttpGet("registros/{id:guid}/arquivo")]
    public async Task<IActionResult> Baixar(Guid id, CancellationToken ct)
    {
        var reg = await db.RegistrosRh.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (reg?.Arquivo is null) return NotFound();
        var c = Path.Combine(Pasta(), reg.Arquivo);
        if (!System.IO.File.Exists(c)) return NotFound();
        return PhysicalFile(c, reg.ArquivoContentType ?? "application/octet-stream", reg.ArquivoNome);
    }

    /// <summary>Vale-transporte do mês: custo = valor diário × dias de trabalho (escala; sem escala = 22);
    /// desconto da colaboradora = menor entre 6% do salário e o custo; empresa paga o resto.</summary>
    [HttpGet("vale-transporte")]
    public async Task<IActionResult> ValeTransporte([FromQuery] Guid empresaId, [FromQuery] int ano, [FromQuery] int mes, CancellationToken ct)
    {
        var ini = new DateTime(ano, mes, 1); var fim = ini.AddMonths(1);
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId).ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var fichas = await (from f in db.FichasColaborador.AsNoTracking()
                            join u in db.Usuarios.AsNoTracking() on f.UsuarioId equals u.Id
                            where f.EmpresaId == empresaId && f.UsaValeTransporte && u.Ativo
                            orderby u.Nome
                            select new { f.UsuarioId, u.Nome, u.Salario, u.LocalEstoqueId, f.ValeTransporteDia }).ToListAsync(ct);
        var ids = fichas.Select(f => f.UsuarioId).ToList();
        var dias = await db.EscalasDia.AsNoTracking()
            .Where(e => e.EmpresaId == empresaId && ids.Contains(e.UsuarioId) && e.Data >= ini && e.Data < fim && e.Tipo == "Trabalho")
            .GroupBy(e => e.UsuarioId).Select(g => new { g.Key, Qtd = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.Qtd, ct);
        var linhas = fichas.Select(f =>
        {
            var temEscala = dias.TryGetValue(f.UsuarioId, out var d);
            var diasTrab = temEscala ? d : 22;
            var custo = Math.Round(f.ValeTransporteDia * diasTrab, 2);
            var teto = Math.Round((f.Salario ?? 0) * 0.06m, 2);
            var desconto = Math.Min(teto, custo);
            return new
            {
                f.UsuarioId, f.Nome, loja = f.LocalEstoqueId is Guid g && lojas.TryGetValue(g, out var n) ? n : null,
                salario = f.Salario ?? 0, valorDia = f.ValeTransporteDia, dias = diasTrab, diasDaEscala = temEscala,
                custo, desconto, empresa = custo - desconto,
            };
        }).ToList();
        return Ok(new { linhas, total = new { custo = linhas.Sum(l => l.custo), desconto = linhas.Sum(l => l.desconto), empresa = linhas.Sum(l => l.empresa) } });
    }

    /// <summary>Dados da empresa para o termo de entrega.</summary>
    [HttpGet("empresa")]
    public async Task<IActionResult> Empresa([FromQuery] Guid empresaId, CancellationToken ct)
        => Ok(await db.Empresas.AsNoTracking().Where(x => x.Id == empresaId)
            .Select(x => new { x.RazaoSocial, x.NomeFantasia, x.Cnpj }).FirstOrDefaultAsync(ct));
}
