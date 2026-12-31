using System.Security.Claims;
using System.Security.Cryptography;
using System.Text;
using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Cadastros.Entities;
using Sistema.Domain.Equipe.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Services;

namespace Sistema.API.Controllers.Equipe;

/// <summary>Textos e listas do processo de admissão (compartilhados entre gestor e link da candidata).</summary>
public static class AdmissaoTextos
{
    public static readonly string[] TiposDocumento =
    [
        "RG ou CNH (frente e verso)", "CPF", "Comprovante de endereço", "Carteira de Trabalho Digital (print)",
        "Título de eleitor", "Certidão de nascimento ou casamento", "Certificado de reservista",
        "Comprovante de escolaridade", "Foto 3x4 / selfie", "Cartão do SUS", "Certidão de nascimento dos filhos",
        "Carteira de vacinação dos filhos (até 6 anos)", "ASO (exame admissional)", "Outro",
    ];

    public static readonly string[] Obrigatorios =
        ["RG ou CNH (frente e verso)", "CPF", "Comprovante de endereço", "Carteira de Trabalho Digital (print)", "Foto 3x4 / selfie"];

    /// <summary>Gera os documentos do processo (contrato + anexos) com os dados atuais.</summary>
    public static async Task<List<AdmissaoDocumentos.Doc>> Documentos(SistemaDbContext db, AdmissaoProcesso p, CancellationToken ct)
    {
        var emp = await db.Empresas.AsNoTracking().FirstAsync(x => x.Id == p.EmpresaId, ct);
        var loja = await db.LocaisEstoque.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.LocalEstoqueId, ct);
        return AdmissaoDocumentos.Gerar(p, emp, loja);
    }

    /// <summary>Carimbo do aceite eletrônico (vai no fim do documento aceito).</summary>
    public static string Carimbo(AdmissaoProcesso p)
    {
        var br = TimeZoneInfo.FindSystemTimeZoneById("America/Sao_Paulo");
        string H(DateTime? d) => d is null ? "" : TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(d.Value, DateTimeKind.Utc), br).ToString("dd/MM/yyyy HH:mm:ss");
        var emp = p.Etapa == AdmissaoProcesso.EtConcluido
            ? $"<br><b>EMPREGADORA:</b> aprovado por {System.Net.WebUtility.HtmlEncode(p.FinalizadoPor)} em {H(p.FinalizadoEm)} (horário de Brasília)."
            : "<br><b>EMPREGADORA:</b> aguardando aprovação.";
        return $"<div class=\"carimbo\"><b>Formalização eletrônica</b><br><b>EMPREGADO(A):</b> {System.Net.WebUtility.HtmlEncode(p.Nome)}, CPF {p.Cpf} — aceito em {H(p.TermosAceitosEm)} (horário de Brasília), IP {System.Net.WebUtility.HtmlEncode(p.TermosIp)}, navegador: {System.Net.WebUtility.HtmlEncode(p.TermosUserAgent)}.<br>Código de verificação: {p.TermosHash}<br>Vale-transporte: {System.Net.WebUtility.HtmlEncode(p.OpcaoValeTransporte)}{emp}</div>";
    }

    public static string Pasta(IWebHostEnvironment env)
    {
        var p = Path.Combine(env.ContentRootPath, "App_Data", "admissao");
        Directory.CreateDirectory(p);
        return p;
    }

    public static readonly Dictionary<string, string> Mimes = new()
    {
        [".jpg"] = "image/jpeg", [".jpeg"] = "image/jpeg", [".png"] = "image/png", [".webp"] = "image/webp",
        [".heic"] = "image/heic", [".pdf"] = "application/pdf",
    };

    /// <summary>Grava o arquivo fora do wwwroot e devolve o registro.</summary>
    public static async Task<(AdmissaoDocumento? doc, string? erro)> Salvar(IWebHostEnvironment env, Guid processoId,
        string tipo, IFormFile? arq, string por, CancellationToken ct)
    {
        if (arq is null || arq.Length == 0) return (null, "Selecione o arquivo.");
        if (arq.Length > 12_000_000) return (null, "Arquivo muito grande (máx. 12 MB).");
        if (!TiposDocumento.Contains(tipo)) return (null, "Tipo de documento inválido.");
        var ext = Path.GetExtension(arq.FileName).ToLowerInvariant();
        if (!Mimes.TryGetValue(ext, out var mime)) return (null, "Envie foto (JPG/PNG/HEIC) ou PDF.");
        var nome = $"{processoId:N}_{Guid.NewGuid():N}{ext}";
        await using (var fs = File.Create(Path.Combine(Pasta(env), nome)))
            await arq.CopyToAsync(fs, ct);
        var nomeOrig = Path.GetFileName(arq.FileName);
        if (nomeOrig.Length > 190) nomeOrig = nomeOrig[^190..];
        return (AdmissaoDocumento.Criar(processoId, tipo, nomeOrig, nome, mime, arq.Length, por), null);
    }

    public static void Apagar(IWebHostEnvironment env, string arquivo)
    {
        try { var c = Path.Combine(Pasta(env), arquivo); if (File.Exists(c)) File.Delete(c); } catch { /* ignora */ }
    }
}

/// <summary>Processo de admissão — tela do gestor (quadro por etapas).</summary>
[ApiController]
[Route("api/admissao")]
[Authorize(Roles = "Administrador,Gerente")]
public class AdmissaoController(SistemaDbContext db, IWebHostEnvironment env, WhatsAppCloudApiService whats,
    ILogger<AdmissaoController> logger) : ControllerBase
{
    private string NomeUsuario => User.FindFirst("nome")?.Value ?? User.FindFirst(ClaimTypes.Name)?.Value ?? "Gestor";

    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var lojas = await db.LocaisEstoque.AsNoTracking().Where(l => l.EmpresaId == empresaId)
            .ToDictionaryAsync(l => l.Id, l => l.Nome, ct);
        var lista = await db.AdmissoesProcesso.AsNoTracking().Where(p => p.EmpresaId == empresaId)
            .OrderByDescending(p => p.AtualizadoEm ?? p.CriadoEm).ToListAsync(ct);
        var ids = lista.Select(p => p.Id).ToList();
        var docs = await db.AdmissoesDocumento.AsNoTracking().Where(d => ids.Contains(d.ProcessoId))
            .GroupBy(d => d.ProcessoId).Select(g => new { g.Key, N = g.Count() }).ToDictionaryAsync(x => x.Key, x => x.N, ct);
        var comAso = (await db.AdmissoesDocumento.AsNoTracking()
            .Where(d => ids.Contains(d.ProcessoId) && d.Tipo == "ASO (exame admissional)").Select(d => d.ProcessoId).ToListAsync(ct)).ToHashSet();
        return Ok(lista.Select(p => new
        {
            p.Id, p.Codigo, p.Nome, p.Celular, p.Cargo, p.Etapa, p.AguardandoQuem, p.DataAdmissao, p.DataLimite,
            p.ExameData, p.ExameApto,
            temAso = comAso.Contains(p.Id),
            p.CriadoEm, atualizadoEm = p.AtualizadoEm ?? p.CriadoEm, p.FinalizadoEm, p.CanceladoPor, p.ConviteEnviadoEm,
            loja = lojas.GetValueOrDefault(p.LocalEstoqueId), documentos = docs.GetValueOrDefault(p.Id),
        }));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obter(Guid id, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        var docs = await db.AdmissoesDocumento.AsNoTracking().Where(d => d.ProcessoId == id).OrderBy(d => d.CriadoEm)
            .Select(d => new { d.Id, d.Tipo, d.NomeOriginal, d.ContentType, d.Tamanho, d.EnviadoPor, d.CriadoEm }).ToListAsync(ct);
        var login = p.Etapa != AdmissaoProcesso.EtConcluido ? null
            : await db.Usuarios.AsNoTracking().Where(u => u.EmpresaId == p.EmpresaId && u.Ativo && u.Cpf == p.Cpf).Select(u => u.Email).FirstOrDefaultAsync(ct);
        return Ok(new
        {
            login, processo = p, documentos = docs, tiposDocumento = AdmissaoTextos.TiposDocumento,
            obrigatorios = AdmissaoTextos.Obrigatorios, politicas = AdmissaoDocumentos.Politicas,
            documentosContrato = (await AdmissaoTextos.Documentos(db, p, ct)).Select(x => new { x.Chave, x.Titulo, x.Digital }),
        });
    }

    public record DocumentacaoReq(string? Representante, List<string>? Politicas, bool BancoHoras);

    [HttpPut("{id:guid}/documentacao")]
    public async Task<IActionResult> Documentacao(Guid id, [FromBody] DocumentacaoReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (p.TermosAceitosEm is not null) return BadRequest(new { mensagem = "A candidata já aceitou o contrato; não dá para mudar." });
        var pol = (r.Politicas ?? []).Where(AdmissaoDocumentos.Politicas.Contains).Distinct();
        p.DefinirDocumentacao(r.Representante, string.Join('|', pol), r.BancoHoras);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    /// <summary>Documento para ver/imprimir. chave = contrato|anexo1..5 (gerado agora) ou "aceito" (texto que ela aceitou + carimbo).</summary>
    [HttpGet("{id:guid}/documento/{chave}")]
    public async Task<IActionResult> Documento(Guid id, string chave, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (chave == "aceito")
        {
            if (p.TermosTexto is null) return NotFound(new { mensagem = "Ainda não aceito." });
            return Content(AdmissaoDocumentos.Pagina("Contrato aceito – " + p.Nome, p.TermosTexto + AdmissaoTextos.Carimbo(p)), "text/html; charset=utf-8");
        }
        if (chave is "vt" or "ficha")
        {
            var emp = await db.Empresas.AsNoTracking().FirstAsync(x => x.Id == p.EmpresaId, ct);
            if (chave == "vt")
            {
                var vt = AdmissaoFicha.DeclaracaoVT(p, emp);
                return vt is null ? NotFound(new { mensagem = "A candidata ainda não escolheu o vale-transporte." })
                    : Content(AdmissaoDocumentos.Pagina("Vale-transporte – " + p.Nome, vt), "text/html; charset=utf-8");
            }
            var loja = await db.LocaisEstoque.AsNoTracking().FirstOrDefaultAsync(x => x.Id == p.LocalEstoqueId, ct);
            var anex = await db.AdmissoesDocumento.AsNoTracking().Where(x => x.ProcessoId == id).ToListAsync(ct);
            return Content(AdmissaoDocumentos.Pagina("Ficha – " + p.Nome, AdmissaoFicha.Ficha(p, emp, loja, anex)), "text/html; charset=utf-8");
        }
        var docs = await AdmissaoTextos.Documentos(db, p, ct);
        var sel = chave == "todos" ? docs : docs.Where(x => x.Chave == chave).ToList();
        if (sel.Count == 0) return NotFound();
        return Content(AdmissaoDocumentos.Pagina(sel[0].Titulo + " – " + p.Nome,
            string.Join("<hr class=\"quebra\">", sel.Select(x => x.Html))), "text/html; charset=utf-8");
    }

    public record SalvarReq(Guid EmpresaId, Guid LocalEstoqueId, string Cpf, string Nome, string Celular, string? Email,
        string Cargo, decimal Salario, DateTime DataAdmissao, DateTime? DataLimite, string? PeriodoExperiencia, bool Comissionado,
        string? Rg = null, DateTime? DataNascimento = null);

    private static string? Validar(SalvarReq r)
    {
        var cpf = new string((r.Cpf ?? "").Where(char.IsDigit).ToArray());
        if (cpf.Length != 11) return "CPF inválido.";
        if (string.IsNullOrWhiteSpace(r.Nome) || r.Nome.Trim().Length < 5) return "Informe o nome completo.";
        var cel = new string((r.Celular ?? "").Where(char.IsDigit).ToArray());
        if (cel.Length is < 10 or > 11) return "Celular inválido (DDD + número).";
        if (string.IsNullOrWhiteSpace(r.Cargo)) return "Informe o departamento/cargo.";
        if (r.Salario <= 0) return "Informe o salário bruto.";
        if (r.LocalEstoqueId == Guid.Empty) return "Selecione a unidade.";
        if (r.Rg?.Trim().Length > 20) return "RG inválido.";
        return null;
    }

    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] SalvarReq r, CancellationToken ct)
    {
        if (Validar(r) is { } e) return BadRequest(new { mensagem = e });
        var cpf = new string(r.Cpf.Where(char.IsDigit).ToArray());
        if (await db.AdmissoesProcesso.AnyAsync(p => p.EmpresaId == r.EmpresaId && p.Cpf == cpf
                && p.Etapa != AdmissaoProcesso.EtConcluido && p.Etapa != AdmissaoProcesso.EtCancelado, ct))
            return BadRequest(new { mensagem = "Já existe um processo aberto para este CPF." });
        var p = AdmissaoProcesso.Criar(r.EmpresaId, r.LocalEstoqueId, cpf, r.Nome, new string(r.Celular.Where(char.IsDigit).ToArray()),
            r.Email?.Trim(), r.Cargo.Trim(), r.Salario, r.DataAdmissao, r.DataLimite, r.PeriodoExperiencia, r.Comissionado);
        p.PreencherIdentificacao(r.Rg, r.DataNascimento);
        db.AdmissoesProcesso.Add(p);
        await db.SaveChangesAsync(ct);
        return Ok(new { p.Id, p.Token, p.Codigo });
    }

    [HttpPut("{id:guid}")]
    public async Task<IActionResult> Atualizar(Guid id, [FromBody] SalvarReq r, CancellationToken ct)
    {
        if (Validar(r) is { } e) return BadRequest(new { mensagem = e });
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        p.Atualizar(r.LocalEstoqueId, new string(r.Cpf.Where(char.IsDigit).ToArray()), r.Nome,
            new string(r.Celular.Where(char.IsDigit).ToArray()), r.Email?.Trim(), r.Cargo.Trim(), r.Salario,
            r.DataAdmissao, r.DataLimite, r.PeriodoExperiencia, r.Comissionado);
        p.PreencherIdentificacao(r.Rg, r.DataNascimento);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    public record EnviarReq(string UrlBase);

    /// <summary>Envia o link para a candidata pelo WhatsApp da loja. Número novo está fora da janela de 24h,
    /// então vai DIRETO o template "admissao_convite" ({{1}}=nome, {{2}}=empresa, {{3}}=link). Texto livre fora da
    /// janela é aceito pela API mas falha depois no webhook (131047) — por isso só é usado se o template falhar.</summary>
    [HttpPost("{id:guid}/enviar-whatsapp")]
    public async Task<IActionResult> EnviarWhatsApp(Guid id, [FromBody] EnviarReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        var link = $"{r.UrlBase.TrimEnd('/')}/#/admissao/{p.Token}";
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
                      .FirstOrDefaultAsync(c => c.EmpresaId == p.EmpresaId && c.LocalEstoqueId == p.LocalEstoqueId, ct)
              ?? await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
                      .FirstOrDefaultAsync(c => c.EmpresaId == p.EmpresaId && c.LocalEstoqueId == null, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp da loja não configurado. Use 'Copiar link'.", link });

        var empresa = await db.Empresas.AsNoTracking().Where(x => x.Id == p.EmpresaId).Select(x => x.NomeFantasia).FirstOrDefaultAsync(ct) ?? "a empresa";
        if (empresa.Replace(" ", "").Contains("ECOGRANEL", StringComparison.OrdinalIgnoreCase)) empresa = "EcoGranel";
        var primeiro = p.Nome.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? p.Nome;
        var fone = p.Celular.StartsWith("55") ? p.Celular : "55" + p.Celular;
        var texto = $"Olá {primeiro}! Seja bem-vinda à {empresa}. Para seguir com a sua admissão, preencha seus dados e envie seus documentos pelo link: {link}";

        var (ok, wam, erroT) = await whats.EnviarTemplate(cfg.PhoneNumberId, cfg.AccessToken, fone,
            "admissao_convite", "pt_BR", [primeiro, empresa, link]);
        string? erro = null;
        if (!ok)
            (ok, wam, erro) = await whats.EnviarTexto(cfg.PhoneNumberId, cfg.AccessToken, fone, texto);
        if (!ok)
        {
            logger.LogWarning("[Admissão] WhatsApp não enviou {Cod}: {E1} / {E2}", p.Codigo, erro, erroT);
            return StatusCode(502, new { mensagem = "O WhatsApp da loja não conseguiu enviar (o modelo de mensagem 'admissao_convite' precisa estar aprovado na Meta). Use 'Copiar link' e mande manualmente.", link });
        }
        db.MensagensWhatsApp.Add(Sistema.Domain.WhatsApp.Entities.MensagemWhatsApp.Enviar(
            p.EmpresaId, fone, p.Nome, texto, wam, localEstoqueId: cfg.LocalEstoqueId));
        p.MarcarConviteEnviado();
        await db.SaveChangesAsync(ct);
        return Ok(new { enviado = true, link });
    }

    public record EtapaReq(string Etapa, string? Motivo);

    /// <summary>Gestor move o processo (aprovar dados → exame → termos → aprovação → concluir) ou devolve à candidata.</summary>
    [HttpPost("{id:guid}/avancar")]
    public async Task<IActionResult> Avancar(Guid id, [FromBody] EtapaReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (!p.Aberto) return BadRequest(new { mensagem = "Processo já finalizado." });
        string? colaborador = null, login = null;
        if (r.Etapa == AdmissaoProcesso.EtConcluido)
        {
            if (p.TermosAceitosEm is null) return BadRequest(new { mensagem = "A candidata ainda não aceitou os termos." });
            p.Concluir(NomeUsuario);
            (colaborador, var u) = await GarantirColaborador(p, ct);
            login = u.Email ?? await CriarLoginPadrao(u, ct);
        }
        else if (AdmissaoProcesso.Etapas.Contains(r.Etapa) && r.Etapa != AdmissaoProcesso.EtCancelado)
        {
            if (r.Etapa == AdmissaoProcesso.EtTermos && string.IsNullOrWhiteSpace(p.Representante))
                return BadRequest(new { mensagem = "Antes de liberar o contrato, informe quem assina pela empresa (Documentação)." });
            p.AvancarPara(r.Etapa);
        }
        else return BadRequest(new { mensagem = "Etapa inválida." });
        await db.SaveChangesAsync(ct);
        return Ok(new { colaborador, login });
    }

    /// <summary>
    /// Admissão concluída → cadastro em Colaboradores.
    /// Retorna "criado", "reativado" (readmissão, mesmo CPF) ou "existente".
    /// </summary>
    private async Task<(string Situacao, Usuario Usuario)> GarantirColaborador(AdmissaoProcesso p, CancellationToken ct)
    {
        var cpf = new string(p.Cpf.Where(char.IsDigit).ToArray());
        var iguais = (await db.Usuarios.Where(u => u.EmpresaId == p.EmpresaId && u.Cpf != null).ToListAsync(ct))
            .Where(u => new string(u.Cpf!.Where(char.IsDigit).ToArray()) == cpf).ToList();
        if (iguais.FirstOrDefault(u => u.Ativo) is { } ativo) return ("existente", ativo);
        if (iguais.FirstOrDefault() is { } antigo)
        {
            var obs = $"{antigo.Observacao}\nReadmissão em {p.DataAdmissao:dd/MM/yyyy} (admissão anterior: {antigo.DataAdmissao:dd/MM/yyyy}).".Trim();
            antigo.EditarDadosColaborador(p.Nome, cpf, p.Celular, p.Cargo, p.Salario, p.DataAdmissao, obs.Length > 500 ? obs[^500..] : obs);
            antigo.DefinirUnidade(p.LocalEstoqueId); antigo.RevogarAcesso(); antigo.Reativar();
            return ("reativado", antigo);
        }
        var novo = Usuario.CriarColaborador(p.EmpresaId, p.Nome, cpf, p.Celular, p.Cargo, p.Salario, p.DataAdmissao);
        novo.DefinirUnidade(p.LocalEstoqueId);
        db.Usuarios.Add(novo);
        return ("criado", novo);
    }

    private const string DominioLogin = "ecogranel.com.br";

    /// <summary>
    /// Login padrão (perfil Atendente): primeironome@ecogranel.com.br, senha = 6 primeiros números do CPF.
    /// Nome repetido vira nome.sobrenome. Retorna o e-mail, ou null se o CPF não permitir a senha.
    /// </summary>
    private async Task<string?> CriarLoginPadrao(Usuario u, CancellationToken ct)
    {
        var cpf = new string((u.Cpf ?? "").Where(char.IsDigit).ToArray());
        var partes = HoleriteLeitor.Normalizar(u.Nome).ToLowerInvariant().Split(' ', StringSplitOptions.RemoveEmptyEntries).ToArray();
        if (cpf.Length != 11 || partes.Length == 0) return null;
        var usados = (await db.Usuarios.AsNoTracking().Where(x => x.EmpresaId == u.EmpresaId && x.Email != null && x.Id != u.Id).Select(x => x.Email!).ToListAsync(ct))
            .ToHashSet(StringComparer.OrdinalIgnoreCase);
        var opcoes = new List<string> { partes[0] };
        if (partes.Length > 1) opcoes.Add($"{partes[0]}.{partes[^1]}");
        opcoes.AddRange(Enumerable.Range(2, 50).Select(n => $"{partes[0]}{n}"));
        var email = opcoes.Select(o => $"{o}@{DominioLogin}").First(e => !usados.Contains(e));
        u.ConcederAcesso(email, BCrypt.Net.BCrypt.HashPassword(u.SenhaPadrao()!), "Atendente");
        return email;
    }

    /// <summary>Cria o cadastro/login padrão de uma admissão já concluída (ex.: concluída antes deste recurso).</summary>
    [HttpPost("{id:guid}/criar-login")]
    public async Task<IActionResult> CriarLogin(Guid id, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.AsNoTracking().FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtConcluido) return BadRequest(new { mensagem = "A admissão ainda não foi concluída." });
        var (_, u) = await GarantirColaborador(p, ct);
        if (u.Email is not null) return BadRequest(new { mensagem = $"Já existe login: {u.Email}" });
        var login = await CriarLoginPadrao(u, ct);
        if (login is null) return BadRequest(new { mensagem = "CPF inválido no cadastro; crie o login em Colaboradores." });
        await db.SaveChangesAsync(ct);
        return Ok(new { login });
    }

    [HttpPost("{id:guid}/devolver")]
    public async Task<IActionResult> Devolver(Guid id, [FromBody] EtapaReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (string.IsNullOrWhiteSpace(r.Motivo)) return BadRequest(new { mensagem = "Diga o que a candidata precisa corrigir." });
        p.Devolver(r.Etapa is AdmissaoProcesso.EtTermos ? AdmissaoProcesso.EtTermos : AdmissaoProcesso.EtDados, r.Motivo.Trim());
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    public record ExameReq(DateTime? Data, string? Local, bool? Apto);

    [HttpPut("{id:guid}/exame")]
    public async Task<IActionResult> Exame(Guid id, [FromBody] ExameReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        p.DefinirExame(r.Data, r.Local?.Trim(), r.Apto);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpPost("{id:guid}/cancelar")]
    public async Task<IActionResult> Cancelar(Guid id, [FromBody] EtapaReq r, CancellationToken ct)
    {
        var p = await db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (p is null) return NotFound();
        if (!p.Aberto) return BadRequest(new { mensagem = "Processo já finalizado." });
        p.Cancelar("Gestor", r.Motivo);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpPost("{id:guid}/documentos")]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> EnviarDocumento(Guid id, [FromForm] string tipo, [FromForm] IFormFile? arquivo, CancellationToken ct)
    {
        if (!await db.AdmissoesProcesso.AnyAsync(x => x.Id == id, ct)) return NotFound();
        var (doc, erro) = await AdmissaoTextos.Salvar(env, id, tipo, arquivo, "Gestor", ct);
        if (doc is null) return BadRequest(new { mensagem = erro });
        db.AdmissoesDocumento.Add(doc);
        await db.SaveChangesAsync(ct);
        return Ok(new { doc.Id });
    }

    [HttpGet("documentos/{docId:guid}/arquivo")]
    public async Task<IActionResult> Arquivo(Guid docId, CancellationToken ct)
    {
        var d = await db.AdmissoesDocumento.AsNoTracking().FirstOrDefaultAsync(x => x.Id == docId, ct);
        if (d is null) return NotFound();
        var c = Path.Combine(AdmissaoTextos.Pasta(env), d.Arquivo);
        if (!System.IO.File.Exists(c)) return NotFound();
        return PhysicalFile(c, d.ContentType, d.NomeOriginal, enableRangeProcessing: false);
    }

    [HttpDelete("documentos/{docId:guid}")]
    public async Task<IActionResult> ApagarDocumento(Guid docId, CancellationToken ct)
    {
        var d = await db.AdmissoesDocumento.FirstOrDefaultAsync(x => x.Id == docId, ct);
        if (d is null) return NotFound();
        db.AdmissoesDocumento.Remove(d);
        await db.SaveChangesAsync(ct);
        AdmissaoTextos.Apagar(env, d.Arquivo);
        return Ok();
    }
}

/// <summary>Link da candidata (sem login): o token de 48 caracteres é a credencial.</summary>
[ApiController]
[Route("api/admissao-publica/{token}")]
[AllowAnonymous]
public class AdmissaoPublicaController(SistemaDbContext db, IWebHostEnvironment env) : ControllerBase
{
    private Task<AdmissaoProcesso?> Processo(string token, CancellationToken ct) =>
        string.IsNullOrWhiteSpace(token) || token.Length < 40
            ? Task.FromResult<AdmissaoProcesso?>(null)
            : db.AdmissoesProcesso.FirstOrDefaultAsync(x => x.Token == token, ct);

    [HttpGet]
    public async Task<IActionResult> Obter(string token, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound(new { mensagem = "Link inválido." });
        var empresa = await db.Empresas.AsNoTracking().Where(x => x.Id == p.EmpresaId).Select(x => x.NomeFantasia).FirstOrDefaultAsync(ct);
        var loja = await db.LocaisEstoque.AsNoTracking().Where(x => x.Id == p.LocalEstoqueId).Select(x => x.Nome).FirstOrDefaultAsync(ct);
        var docs = await db.AdmissoesDocumento.AsNoTracking().Where(d => d.ProcessoId == p.Id && d.EnviadoPor == "Candidato")
            .OrderBy(d => d.CriadoEm).Select(d => new { d.Id, d.Tipo, d.NomeOriginal }).ToListAsync(ct);
        return Ok(new
        {
            p.Nome, p.Cpf, p.Celular, p.Email, p.Cargo, p.DataAdmissao, p.DataLimite, p.Etapa, p.AguardandoQuem,
            p.DadosJson, p.DadosEnviadosEm, p.ExameData, p.ExameLocal, p.TermosAceitosEm, p.Motivo, empresa, loja,
            aso = await db.AdmissoesDocumento.AsNoTracking().Where(d => d.ProcessoId == p.Id && d.Tipo == AsoTipo)
                .OrderByDescending(d => d.CriadoEm).Select(d => new { d.Id, d.NomeOriginal, d.CriadoEm }).FirstOrDefaultAsync(ct),
            documentos = docs, tiposDocumento = AdmissaoTextos.TiposDocumento.Where(t => t != "ASO (exame admissional)"),
            obrigatorios = AdmissaoTextos.Obrigatorios,
            documentosContrato = p.Etapa == AdmissaoProcesso.EtTermos
                ? (await AdmissaoTextos.Documentos(db, p, ct)).Where(x => x.Digital).Select(x => new { x.Titulo, x.Html })
                : null,
            termosHash = p.Etapa == AdmissaoProcesso.EtTermos ? AdmissaoDocumentos.Pacote(await AdmissaoTextos.Documentos(db, p, ct)).hash : null,
        });
    }

    public record DadosReq(string Json, bool Enviar);

    [HttpPut("dados")]
    public async Task<IActionResult> Dados(string token, [FromBody] DadosReq r, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtDados || p.AguardandoQuem != "Candidato")
            return BadRequest(new { mensagem = "Seus dados já foram enviados." });
        if (r.Json is null || r.Json.Length > 20_000) return BadRequest(new { mensagem = "Dados inválidos." });
        if (r.Enviar)
        {
            var tipos = await db.AdmissoesDocumento.Where(d => d.ProcessoId == p.Id).Select(d => d.Tipo).ToListAsync(ct);
            var faltam = AdmissaoTextos.Obrigatorios.Where(o => !tipos.Contains(o)).ToList();
            if (faltam.Count > 0)
            {
                // Guarda o que foi digitado mesmo sem enviar: antes a recusa jogava tudo fora.
                p.SalvarDados(r.Json, false);
                await db.SaveChangesAsync(ct);
                return BadRequest(new { mensagem = "Falta a foto de: " + string.Join(", ", faltam) + ". O que você digitou está salvo." });
            }
        }
        p.SalvarDados(r.Json, r.Enviar);
        await db.SaveChangesAsync(ct);
        return Ok();
    }

    [HttpPost("documentos")]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> Documento(string token, [FromForm] string tipo, [FromForm] IFormFile? arquivo, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtDados || p.AguardandoQuem != "Candidato")
            return BadRequest(new { mensagem = "Não é possível enviar documentos nesta etapa." });
        if (await db.AdmissoesDocumento.CountAsync(d => d.ProcessoId == p.Id, ct) >= 40)
            return BadRequest(new { mensagem = "Limite de documentos atingido." });
        var (doc, erro) = await AdmissaoTextos.Salvar(env, p.Id, tipo, arquivo, "Candidato", ct);
        if (doc is null) return BadRequest(new { mensagem = erro });
        db.AdmissoesDocumento.Add(doc);
        await db.SaveChangesAsync(ct);
        return Ok(new { doc.Id });
    }

    private const string AsoTipo = "ASO (exame admissional)";

    /// <summary>O candidato envia a foto/PDF do ASO depois de fazer o exame (etapa Exame Admissional). Substitui o anterior dele.</summary>
    [HttpPost("aso")]
    [RequestSizeLimit(13_000_000)]
    public async Task<IActionResult> EnviarAso(string token, [FromForm] IFormFile? arquivo, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtExame) return BadRequest(new { mensagem = "O ASO só pode ser enviado na etapa do exame admissional." });
        var (doc, erro) = await AdmissaoTextos.Salvar(env, p.Id, AsoTipo, arquivo, "Candidato", ct);
        if (doc is null) return BadRequest(new { mensagem = erro });
        var antigos = await db.AdmissoesDocumento.Where(d => d.ProcessoId == p.Id && d.Tipo == AsoTipo && d.EnviadoPor == "Candidato").ToListAsync(ct);
        db.AdmissoesDocumento.RemoveRange(antigos);
        db.AdmissoesDocumento.Add(doc);
        await db.SaveChangesAsync(ct);
        foreach (var a in antigos) AdmissaoTextos.Apagar(env, a.Arquivo);
        return Ok(new { doc.Id });
    }

    [HttpDelete("documentos/{docId:guid}")]
    public async Task<IActionResult> ApagarDocumento(string token, Guid docId, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtDados || p.AguardandoQuem != "Candidato") return BadRequest(new { mensagem = "Dados já enviados." });
        var d = await db.AdmissoesDocumento.FirstOrDefaultAsync(x => x.Id == docId && x.ProcessoId == p.Id && x.EnviadoPor == "Candidato", ct);
        if (d is null) return NotFound();
        db.AdmissoesDocumento.Remove(d);
        await db.SaveChangesAsync(ct);
        AdmissaoTextos.Apagar(env, d.Arquivo);
        return Ok();
    }

    /// <summary>Cópia do contrato aceito, para a candidata guardar/imprimir.</summary>
    [HttpGet("contrato")]
    public async Task<IActionResult> Contrato(string token, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p?.TermosTexto is null) return NotFound();
        return Content(AdmissaoDocumentos.Pagina("Meu contrato", p.TermosTexto + AdmissaoTextos.Carimbo(p)), "text/html; charset=utf-8");
    }

    public record TermosReq(string Hash, string? ValeTransporte);

    [HttpPost("termos")]
    public async Task<IActionResult> Termos(string token, [FromBody] TermosReq r, CancellationToken ct)
    {
        var p = await Processo(token, ct);
        if (p is null) return NotFound();
        if (p.Etapa != AdmissaoProcesso.EtTermos) return BadRequest(new { mensagem = "Os termos não estão disponíveis nesta etapa." });
        var (texto, hash) = AdmissaoDocumentos.Pacote(await AdmissaoTextos.Documentos(db, p, ct));
        if (r.Hash != hash) return BadRequest(new { mensagem = "O contrato foi atualizado pela empresa. Recarregue a página e leia de novo." });
        if (string.IsNullOrWhiteSpace(r.ValeTransporte)) return BadRequest(new { mensagem = "Informe se deseja vale-transporte." });
        var ua = Request.Headers.UserAgent.ToString();
        p.AceitarTermos(hash, texto, HttpContext.Connection.RemoteIpAddress?.ToString(), ua.Length > 300 ? ua[..300] : ua,
            r.ValeTransporte.Length > 300 ? r.ValeTransporte[..300] : r.ValeTransporte);
        await db.SaveChangesAsync(ct);
        return Ok();
    }
}
