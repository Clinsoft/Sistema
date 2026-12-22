using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Shared.Interfaces;
using Sistema.Domain.WhatsApp.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Services;
using System.Text.Json;

namespace Sistema.API.Controllers.WhatsApp;

[ApiController]
[Route("api/whatsapp/mensagem")]
[Sistema.API.Auth.RequerRecurso(Sistema.Domain.Assinaturas.Recurso.Whatsapp)]
public class WhatsAppMensagemController(
    SistemaDbContext db,
    IUnitOfWork uow,
    WhatsAppCloudApiService whatsAppService,
    WhatsAppIaAtendenteService iaAtendente,
    IConfiguration config) : ControllerBase
{
    // ─── Configuração ─────────────────────────────────────────────────────────

    [HttpGet("config")]
    [Authorize]
    public async Task<IActionResult> ObterConfig([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId, ct)
            ?? ConfiguracaoWhatsAppMensagem.Criar(empresaId, localEstoqueId);

        return Ok(new
        {
            cfg.Id,
            cfg.PhoneNumberId,
            // AccessToken mascarado — só exibe últimos 6 caracteres
            AccessTokenMask = cfg.AccessToken is null ? null
                : "****" + cfg.AccessToken[^Math.Min(6, cfg.AccessToken.Length)..],
            cfg.BusinessAccountId,
            cfg.WebhookVerifyToken,
            cfg.AppId,
            cfg.Ativo,
            cfg.EnviarAniversario,
            cfg.EnviarPromocoes,
            cfg.EnviarNovidades,
            cfg.HoraDisparo,
            cfg.IaAtendimentoAtiva,
            cfg.EnviarResumoDiario,
            cfg.TelefoneResumoDiario,
            cfg.EnviarBoasVindas,
            cfg.MensagemBoasVindas,
        });
    }

    [HttpPut("config")]
    [Authorize]
    public async Task<IActionResult> SalvarConfig(
        [FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, [FromBody] SalvarConfigWhatsAppRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId, ct);

        if (cfg is null)
        {
            cfg = ConfiguracaoWhatsAppMensagem.Criar(empresaId, localEstoqueId);
            db.ConfiguracoesWhatsAppMensagem.Add(cfg);
        }

        // Só atualiza o token se um novo valor foi enviado (não começa com ****)
        var token = req.AccessToken?.StartsWith("****") == true
            ? (await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
               .Where(c => c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId)
               .Select(c => c.AccessToken)
               .FirstOrDefaultAsync(ct))
            : req.AccessToken;

        cfg.Atualizar(req.PhoneNumberId, token, req.BusinessAccountId,
            req.WebhookVerifyToken, req.AppId,
            req.Ativo, req.EnviarAniversario, req.EnviarPromocoes, req.EnviarNovidades,
            req.HoraDisparo);
        cfg.DefinirIaAtendimento(req.IaAtendimentoAtiva);
        cfg.DefinirResumoDiario(req.EnviarResumoDiario, req.TelefoneResumoDiario);
        cfg.DefinirBoasVindas(req.EnviarBoasVindas, req.MensagemBoasVindas);

        await uow.SalvarAsync(ct);
        return NoContent();
    }

    /// <summary>Dispara o resumo diário AGORA (teste), para os números configurados.</summary>
    [HttpPost("resumo-diario/testar")]
    [Authorize(Roles = "Administrador,Gerente")]
    public async Task<IActionResult> TestarResumoDiario(
        [FromServices] Sistema.Infrastructure.Jobs.ResumoDiarioJob job, CancellationToken ct)
    {
        await job.ExecutarAsync();
        return Ok(new { mensagem = "Resumo diário disparado. Confira os números configurados." });
    }

    // ─── Configuração do Catálogo (bloco separado na tela) ────────────────────

    [HttpGet("/api/whatsapp/configuracao")]
    [Authorize]
    public async Task<IActionResult> ObterConfigCatalogo([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId, ct)
            ?? ConfiguracaoWhatsAppMensagem.Criar(empresaId, localEstoqueId);

        return Ok(new
        {
            cfg.PhoneNumberId,
            AccessToken = cfg.AccessToken is null ? "" : "****" + cfg.AccessToken[^Math.Min(6, cfg.AccessToken.Length)..],
            cfg.CatalogId,
            cfg.NumeroWhatsApp,
            cfg.Ativo,
        });
    }

    [HttpPut("/api/whatsapp/configuracao")]
    [Authorize]
    public async Task<IActionResult> SalvarConfigCatalogo(
        [FromBody] SalvarConfigCatalogoRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId && c.LocalEstoqueId == req.LocalEstoqueId, ct);
        if (cfg is null)
        {
            cfg = ConfiguracaoWhatsAppMensagem.Criar(req.EmpresaId, req.LocalEstoqueId);
            db.ConfiguracoesWhatsAppMensagem.Add(cfg);
        }

        // Catálogo por feed: só grava CatalogId (informativo) e o número do link.
        // NÃO toca no Access Token nem no Phone Number ID (do bloco de mensagens).
        cfg.AtualizarCatalogo(req.CatalogId, req.NumeroWhatsApp);
        await uow.SalvarAsync(ct);
        return NoContent();
    }

    // ─── Templates ────────────────────────────────────────────────────────────

    [HttpGet("templates")]
    [Authorize]
    public async Task<IActionResult> ListarTemplates([FromQuery] Guid empresaId, CancellationToken ct)
        => Ok(await db.TemplatesWhatsAppMensagem.AsNoTracking()
            .Where(t => t.EmpresaId == empresaId && t.Ativo)
            .OrderBy(t => t.TipoDisparo)
            .ToListAsync(ct));

    [HttpPost("templates")]
    [Authorize]
    public async Task<IActionResult> CriarTemplate(
        [FromQuery] Guid empresaId, [FromBody] CriarTemplateWhatsAppRequest req, CancellationToken ct)
    {
        var tipo = Enum.Parse<TipoDisparoWhatsApp>(req.TipoDisparo);
        var t    = TemplateWhatsAppMensagem.Criar(empresaId, req.NomeMeta, tipo,
            req.Idioma ?? "pt_BR", req.VariaveisJson, req.ExemploTexto);
        db.TemplatesWhatsAppMensagem.Add(t);
        await uow.SalvarAsync(ct);
        return Ok(new { t.Id });
    }

    [HttpPut("templates/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> AtualizarTemplate(Guid id, [FromBody] CriarTemplateWhatsAppRequest req, CancellationToken ct)
    {
        var t = await db.TemplatesWhatsAppMensagem.FindAsync([id], ct);
        if (t is null) return NotFound();
        t.Atualizar(req.NomeMeta, req.Idioma ?? "pt_BR", req.VariaveisJson, req.ExemploTexto);
        await uow.SalvarAsync(ct);
        return NoContent();
    }

    /// <summary>Remove o template cadastrado (só do sistema — não afeta a Meta).</summary>
    [HttpDelete("templates/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> ExcluirTemplate(Guid id, CancellationToken ct)
    {
        var t = await db.TemplatesWhatsAppMensagem.FindAsync([id], ct);
        if (t is null) return NotFound();
        db.TemplatesWhatsAppMensagem.Remove(t);
        await uow.SalvarAsync(ct);
        return NoContent();
    }

    /// <summary>Lista templates aprovados diretamente na Meta (requer config válida).</summary>
    [HttpGet("templates/meta")]
    [Authorize]
    public async Task<IActionResult> ListarTemplatesMeta([FromQuery] Guid empresaId, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId, ct);

        if (cfg?.BusinessAccountId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "Configure o Business Account ID e o Access Token primeiro." });

        var (templates, erro) = await whatsAppService.ListarTemplatesAprovados(
            cfg.BusinessAccountId, cfg.AccessToken);

        if (erro is not null)
            return StatusCode(502, new { mensagem = $"A Meta recusou a consulta: {erro}" });

        return Ok(templates);
    }

    /// <summary>Cria um template de promoção padrão na Meta e envia para análise.
    /// Usa a arte mais recente como imagem de exemplo do cabeçalho, se houver.</summary>
    [HttpPost("templates/criar-promocao")]
    [Authorize]
    public async Task<IActionResult> CriarTemplatePromocao(
        [FromBody] CriarTemplatePromocaoRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId, ct);
        if (cfg?.BusinessAccountId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "Configure o Business Account ID e o Access Token primeiro." });

        // Mensagem SÓ TEXTO (sem imagem): {{1}} = primeiro nome do cliente,
        // {{2}} = lista das ofertas de 30% da loja (montada no disparo, em uma linha).
        var corpo =
            $"🌿 Ofertas {Sistema.Infrastructure.Branding.BrandingRuntime.Atual.Nome}!\n\n" +
            "Olá {{1}}, separamos ofertas especiais pra você:\n\n" +
            "{{2}}\n\n" +
            "Válido enquanto durar o estoque. Passe na loja ou responda aqui! 🛒";
        var exemplos = new[]
        {
            "João",
            "Cookies Coco de R$ 10,00 por R$ 7,00 • Tapioca de R$ 8,00 por R$ 5,60",
        };
        // Nome ÚNICO por criação: a Meta bloqueia recriar um template com nome/idioma
        // que foi excluído (trava de ~30 dias). Sufixo data+aleatório evita a colisão.
        var baseNome = string.IsNullOrWhiteSpace(req.Nome) ? "promocao_ofertas" : req.Nome!.Trim().ToLowerInvariant();
        baseNome = System.Text.RegularExpressions.Regex.Replace(baseNome, "[^a-z0-9_]+", "_").Trim('_');
        if (string.IsNullOrEmpty(baseNome)) baseNome = "promocao_ofertas";
        var nome = $"{baseNome}_{DateTime.Now:yyyyMMdd}_{Guid.NewGuid().ToString("N")[..6]}";

        var (ok, status, erro) = await whatsAppService.CriarTemplateAsync(
            cfg.BusinessAccountId, cfg.AccessToken, cfg.AppId,
            nome, corpo, exemplos, null, "MARKETING", ct);

        if (!ok)
            return StatusCode(502, new { mensagem = $"A Meta recusou a criação: {erro}" });

        // Mapeamento das variáveis: {{1}}→primeiro nome, {{2}}→lista de ofertas.
        // Registra este template como o de PROMOÇÃO (desativa os anteriores do tipo),
        // para o disparo automático usá-lo assim que a Meta aprovar.
        var variaveisJson = "[{\"posicao\":1,\"campo\":\"primeiro_nome\"},{\"posicao\":2,\"campo\":\"ofertas_lista\"}]";
        var irmaos = await db.TemplatesWhatsAppMensagem
            .Where(t => t.EmpresaId == req.EmpresaId && t.TipoDisparo == TipoDisparoWhatsApp.Promocao && t.Ativo)
            .ToListAsync(ct);
        foreach (var s in irmaos) s.Desativar();

        var jaExiste = await db.TemplatesWhatsAppMensagem
            .FirstOrDefaultAsync(t => t.EmpresaId == req.EmpresaId && t.NomeMeta == nome, ct);
        if (jaExiste is null)
        {
            var novo = TemplateWhatsAppMensagem.Criar(
                req.EmpresaId, nome, TipoDisparoWhatsApp.Promocao, "pt_BR", variaveisJson, corpo);
            db.TemplatesWhatsAppMensagem.Add(novo);
        }
        else
        {
            jaExiste.Ativar();
            jaExiste.Atualizar(nome, "pt_BR", variaveisJson, corpo);
            jaExiste.DefinirHeaderMidia(null, null);
        }
        await uow.SalvarAsync(ct);

        return Ok(new { nome, status, comImagem = false });
    }

    /// <summary>Cria um template PERSONALIZADO na Meta e envia para análise.</summary>
    [HttpPost("templates/criar-custom")]
    [Authorize]
    public async Task<IActionResult> CriarTemplateCustom(
        [FromBody] CriarTemplateCustomRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId, ct);
        if (cfg?.BusinessAccountId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "Configure o Business Account ID e o Access Token primeiro." });
        if (string.IsNullOrWhiteSpace(req.Nome) || string.IsNullOrWhiteSpace(req.Corpo))
            return BadRequest(new { mensagem = "Informe o nome e o corpo do template." });

        var nome = req.Nome.Trim().ToLowerInvariant().Replace(' ', '_');
        var categoria = string.IsNullOrWhiteSpace(req.Categoria) ? "UTILITY" : req.Categoria.ToUpperInvariant();

        // Mídia de cabeçalho (opcional): imagem/vídeo/documento enviado do computador
        // (ImagemBase64, com prefixo data:) e, se não houver, uma arte já gerada (ComImagem).
        byte[]? imagem = null;
        var mime = "image/png";
        if (!string.IsNullOrWhiteSpace(req.ImagemBase64))
        {
            // Extrai o mime do prefixo data:<mime>;base64,
            var m = System.Text.RegularExpressions.Regex.Match(req.ImagemBase64, @"^data:([^;]+);base64,");
            if (m.Success) mime = m.Groups[1].Value.ToLowerInvariant();
            var b64 = req.ImagemBase64.Contains(',') ? req.ImagemBase64[(req.ImagemBase64.IndexOf(',') + 1)..] : req.ImagemBase64;
            try { imagem = Convert.FromBase64String(b64); } catch { imagem = null; }
            if (imagem is null || imagem.Length == 0)
                return BadRequest(new { mensagem = "Não foi possível ler o arquivo enviado. Use JPG/PNG, MP4 ou PDF." });
        }
        else if (req.ComImagem)
        {
            var arte = await db.ArtesMarketing.AsNoTracking()
                .Where(a => a.EmpresaId == req.EmpresaId && a.UrlExportada != null)
                .OrderByDescending(a => a.CriadoEm).FirstOrDefaultAsync(ct);
            if (arte?.UrlExportada is { } url)
            {
                var caminho = Path.Combine("wwwroot", url.TrimStart('/'));
                if (System.IO.File.Exists(caminho)) imagem = await System.IO.File.ReadAllBytesAsync(caminho, ct);
            }
        }

        // Formato do cabeçalho a partir do mime.
        var headerFormat = mime.StartsWith("video") ? "VIDEO" : mime.Contains("pdf") ? "DOCUMENT" : "IMAGE";
        var tipoMidia = headerFormat.ToLowerInvariant();          // image | video | document
        var ext = mime.Contains("mp4") ? "mp4" : mime.Contains("pdf") ? "pdf" : mime.Contains("jpeg") ? "jpg" : "png";

        var (ok, status, erro) = await whatsAppService.CriarTemplateAsync(
            cfg.BusinessAccountId, cfg.AccessToken, cfg.AppId,
            nome, req.Corpo, (req.Exemplos ?? []).ToList(), imagem, categoria, ct, headerFormat, mime);

        if (!ok)
            return StatusCode(502, new { mensagem = $"A Meta recusou a criação: {erro}" });

        // Salva a mídia num caminho público para reutilizar no envio (a Meta exige o arquivo
        // do cabeçalho em cada disparo; sem ele dá erro 132012).
        string? headerUrl = null;
        if (imagem is { Length: > 0 })
        {
            var dir = Path.Combine("wwwroot", "uploads", "templates");
            Directory.CreateDirectory(dir);
            var arquivo = $"{nome}.{ext}";
            await System.IO.File.WriteAllBytesAsync(Path.Combine(dir, arquivo), imagem, ct);
            headerUrl = $"/uploads/templates/{arquivo}";
        }

        // Cadastra localmente (aparece na aba Templates com o selo de status "Em análise").
        var existente = await db.TemplatesWhatsAppMensagem
            .FirstOrDefaultAsync(t => t.EmpresaId == req.EmpresaId && t.NomeMeta == nome, ct);
        if (existente is null)
        {
            var novo = TemplateWhatsAppMensagem.Criar(
                req.EmpresaId, nome, TipoDisparoWhatsApp.Personalizado, "pt_BR", null, req.Corpo);
            if (headerUrl != null) novo.DefinirHeaderMidia(AbsolutizarUrl(headerUrl), tipoMidia);
            db.TemplatesWhatsAppMensagem.Add(novo);
            await uow.SalvarAsync(ct);
        }
        else if (headerUrl != null)
        {
            existente.DefinirHeaderMidia(AbsolutizarUrl(headerUrl), tipoMidia);
            await uow.SalvarAsync(ct);
        }

        return Ok(new { nome, status, comMidia = imagem != null, tipo = tipoMidia });
    }

    // Fuso do Brasil (Linux usa IANA; fallback Windows e, por último, UTC-3 fixo).
    private static readonly TimeZoneInfo _tzBrasil = ResolverTzBrasil();
    private static TimeZoneInfo ResolverTzBrasil()
    {
        foreach (var id in new[] { "America/Sao_Paulo", "E. South America Standard Time" })
            try { return TimeZoneInfo.FindSystemTimeZoneById(id); } catch { }
        return TimeZoneInfo.CreateCustomTimeZone("BRT", TimeSpan.FromHours(-3), "BRT", "BRT");
    }
    private static DateTime ParaBrasil(DateTime utc)
        => TimeZoneInfo.ConvertTimeFromUtc(DateTime.SpecifyKind(utc, DateTimeKind.Utc), _tzBrasil);

    /// <summary>Transforma um caminho relativo (/uploads/...) em URL pública absoluta (a Meta exige).</summary>
    private string AbsolutizarUrl(string relativa)
        => relativa.StartsWith("http", StringComparison.OrdinalIgnoreCase)
            ? relativa
            : $"{Request.Scheme}://{Request.Host}{relativa}";

    /// <summary>
    /// Cria um template na Meta usando uma ARTE específica como imagem do cabeçalho
    /// e o vincula a um Tipo de Disparo (Aniversário/Promoção/…). Registra o template
    /// local com esse tipo e ativo, para o disparo automático das 8h usá-lo.
    /// </summary>
    [HttpPost("templates/criar-de-arte")]
    [Authorize]
    public async Task<IActionResult> CriarTemplateDeArte(
        [FromBody] CriarTemplateDeArteRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId, ct);
        if (cfg?.BusinessAccountId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "Configure o Business Account ID e o Access Token primeiro." });
        if (string.IsNullOrWhiteSpace(req.Nome) || string.IsNullOrWhiteSpace(req.Corpo))
            return BadRequest(new { mensagem = "Informe o nome e o corpo do template." });

        // Imagem do cabeçalho = a arte escolhida.
        byte[]? imagem = null;
        var arte = await db.ArtesMarketing.AsNoTracking()
            .FirstOrDefaultAsync(a => a.Id == req.ArteId && a.EmpresaId == req.EmpresaId, ct);
        if (arte?.UrlExportada is { } url)
        {
            var caminho = Path.Combine("wwwroot", url.TrimStart('/'));
            if (System.IO.File.Exists(caminho)) imagem = await System.IO.File.ReadAllBytesAsync(caminho, ct);
        }
        if (imagem is null)
            return BadRequest(new { mensagem = "A arte não tem imagem exportada. Gere ou suba a imagem primeiro." });

        var nome = req.Nome.Trim().ToLowerInvariant().Replace(' ', '_');
        var tipoDisparo = Enum.TryParse<TipoDisparoWhatsApp>(req.TipoDisparo, out var td)
            ? td : TipoDisparoWhatsApp.Personalizado;
        // Categoria Meta: Aniversário/Novidade/Promoção são MARKETING; demais UTILITY.
        var categoria = tipoDisparo is TipoDisparoWhatsApp.Aniversario
            or TipoDisparoWhatsApp.Promocao or TipoDisparoWhatsApp.Novidade
            ? "MARKETING" : "UTILITY";

        var (ok, status, erro) = await whatsAppService.CriarTemplateAsync(
            cfg.BusinessAccountId, cfg.AccessToken, cfg.AppId,
            nome, req.Corpo, (req.Exemplos ?? []).ToList(), imagem, categoria, ct);

        if (!ok)
            return StatusCode(502, new { mensagem = $"A Meta recusou a criação: {erro}" });

        // Registra o template local com o tipo escolhido. Para os tipos automáticos
        // (Aniversário/Promoção/Novidade) só pode haver um ativo por tipo — desativa os demais.
        var jaExiste = await db.TemplatesWhatsAppMensagem
            .FirstOrDefaultAsync(t => t.EmpresaId == req.EmpresaId && t.NomeMeta == nome, ct);

        if (tipoDisparo is TipoDisparoWhatsApp.Aniversario
            or TipoDisparoWhatsApp.Promocao or TipoDisparoWhatsApp.Novidade)
        {
            var irmaos = await db.TemplatesWhatsAppMensagem
                .Where(t => t.EmpresaId == req.EmpresaId && t.TipoDisparo == tipoDisparo && t.Ativo)
                .ToListAsync(ct);
            foreach (var s in irmaos.Where(s => s.NomeMeta != nome)) s.Desativar();
        }

        // Cabeçalho de imagem = a arte. Persiste a URL para o disparo enviar a imagem
        // (sem isso, a Meta recusa com erro 132012 "expected IMAGE, received UNKNOWN").
        var headerArte = AbsolutizarUrl(arte!.UrlExportada!);

        if (jaExiste is null)
        {
            var novo = TemplateWhatsAppMensagem.Criar(
                req.EmpresaId, nome, tipoDisparo, "pt_BR", req.VariaveisJson, req.Corpo);
            novo.DefinirHeaderMidia(headerArte, "IMAGE");
            db.TemplatesWhatsAppMensagem.Add(novo);
        }
        else
        {
            jaExiste.Ativar();
            jaExiste.Atualizar(nome, "pt_BR", req.VariaveisJson, req.Corpo);
            jaExiste.DefinirHeaderMidia(headerArte, "IMAGE");
        }
        await uow.SalvarAsync(ct);

        return Ok(new { nome, status, tipoDisparo = tipoDisparo.ToString() });
    }

    // ─── Envio manual ─────────────────────────────────────────────────────────

    [HttpPost("enviar")]
    [Authorize]
    public async Task<IActionResult> EnviarManual(
        [FromBody] EnviarMensagemRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId && c.LocalEstoqueId == req.LocalEstoqueId, ct);

        if (cfg is null || !cfg.Ativo || cfg.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp não configurado ou inativo." });

        var tipo = Enum.TryParse<TipoDisparoWhatsApp>(req.TipoDisparo, out var t)
            ? t : TipoDisparoWhatsApp.Personalizado;

        var historico = HistoricoMensagemWhatsApp.Criar(
            req.EmpresaId, req.ClienteId, req.Telefone, req.NomeDestinatario,
            tipo, req.TemplateName, req.LocalEstoqueId);

        db.HistoricosMensagensWhatsApp.Add(historico);
        await uow.SalvarAsync(ct);

        var (sucesso, wamId, erro) = await whatsAppService.EnviarTemplate(
            cfg.PhoneNumberId, cfg.AccessToken,
            req.Telefone, req.TemplateName, req.Idioma ?? "pt_BR", req.Variaveis ?? [],
            req.HeaderImageUrl);

        if (sucesso) historico.MarcarEnviada(wamId!);
        else         historico.MarcarFalha(erro ?? "Erro desconhecido");

        await uow.SalvarAsync(ct);

        return sucesso
            ? Ok(new { mensagem = "Mensagem enviada com sucesso!", wamId })
            : StatusCode(502, new { mensagem = "Falha no envio.", erro });
    }

    // ─── Disparos manuais de campanha ─────────────────────────────────────────

    /// <summary>Enfileira imediatamente o job de promoções para esta empresa.</summary>
    [HttpPost("disparar-promocao")]
    [Authorize]
    public IActionResult DispararPromocaoAgora([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, [FromQuery] bool forcar = false)
    {
        Hangfire.BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.WhatsAppDisparoJob>(
            j => j.DispararPromocaoManualAsync(empresaId, localEstoqueId, forcar));
        return Accepted(new { mensagem = "Disparo de promoção enfileirado. Aguarde alguns instantes." });
    }

    /// <summary>Enfileira imediatamente o job de novidades para esta empresa.</summary>
    [HttpPost("disparar-novidade")]
    [Authorize]
    public IActionResult DispararNovidadeAgora([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId)
    {
        Hangfire.BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.WhatsAppDisparoJob>(
            j => j.DispararNovidadeManualAsync(empresaId, localEstoqueId));
        return Accepted(new { mensagem = "Disparo de novidade enfileirado. Aguarde alguns instantes." });
    }

    /// <summary>Dispara a promoção ativa para os clientes de TODAS as lojas ativas da empresa,
    /// cada loja pelo seu próprio número. Restrito a chamadas LOCAIS (loopback), sem proxy —
    /// usado para o disparo pós-aprovação da Meta sem depender de uma sessão logada.</summary>
    [HttpPost("disparar-promocao-todas-lojas")]
    [AllowAnonymous]
    public async Task<IActionResult> DispararPromocaoTodasLojas(
        [FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, [FromQuery] bool forcar,
        CancellationToken ct)
    {
        var ip = HttpContext.Connection.RemoteIpAddress;
        if (ip is null || !System.Net.IPAddress.IsLoopback(ip) || Request.Headers.ContainsKey("X-Forwarded-For"))
            return NotFound();   // endpoint de manutenção: só chamadas locais

        var lojas = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId && c.Ativo
                     && c.PhoneNumberId != null && c.AccessToken != null
                     && (localEstoqueId == null || c.LocalEstoqueId == localEstoqueId))
            .Select(c => c.LocalEstoqueId)
            .ToListAsync(ct);

        foreach (var loja in lojas)
            Hangfire.BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.WhatsAppDisparoJob>(
                j => j.DispararPromocaoManualAsync(empresaId, loja, forcar));

        return Ok(new { mensagem = "Disparo de promoção enfileirado.", lojas = lojas.Count, forcar });
    }

    /// <summary>
    /// Dispara um TEMPLATE aprovado (escolhido) para TODOS os clientes de TODAS as lojas ativas
    /// da empresa, cada loja pelo seu próprio número. Colaboradores são excluídos.
    /// </summary>
    [HttpPost("disparar-template")]
    [Authorize]
    public async Task<IActionResult> DispararTemplate([FromQuery] Guid empresaId, [FromQuery] string nomeMeta, CancellationToken ct)
    {
        if (User.IsInRole("Atendente")) return Forbid();
        if (string.IsNullOrWhiteSpace(nomeMeta))
            return BadRequest(new { mensagem = "Informe o template a disparar." });

        var lojas = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .Where(c => c.EmpresaId == empresaId && c.Ativo
                     && c.PhoneNumberId != null && c.AccessToken != null)
            .Select(c => c.LocalEstoqueId)
            .ToListAsync(ct);

        if (lojas.Count == 0)
            return BadRequest(new { mensagem = "Nenhuma loja com WhatsApp configurado." });

        var primeiro = true;
        foreach (var loja in lojas)
        {
            var incluirSemLoja = primeiro; primeiro = false;
            Hangfire.BackgroundJob.Enqueue<Sistema.Infrastructure.Jobs.WhatsAppDisparoJob>(
                j => j.DispararTemplateManualAsync(empresaId, nomeMeta, loja, incluirSemLoja));
        }
        return Ok(new { mensagem = $"Disparo do template enfileirado para {lojas.Count} loja(s), cada uma pelo seu número.", lojas = lojas.Count });
    }

    // ─── Histórico ────────────────────────────────────────────────────────────

    [HttpGet("historico")]
    [Authorize]
    public async Task<IActionResult> Historico(
        [FromQuery] Guid empresaId,
        [FromQuery] Guid? localEstoqueId,
        [FromQuery] string? tipo,
        [FromQuery] string? status,
        [FromQuery] int pagina = 1,
        CancellationToken ct = default)
    {
        var query = db.HistoricosMensagensWhatsApp.AsNoTracking()
            .Where(h => h.EmpresaId == empresaId
                     && (localEstoqueId == null || h.LocalEstoqueId == localEstoqueId));

        // O resumo do gestor é interno: a atendente não vê.
        if (User.IsInRole("Atendente"))
            query = query.Where(h => !h.TemplateName.StartsWith("resumo_"));

        if (Enum.TryParse<TipoDisparoWhatsApp>(tipo, out var td))
            query = query.Where(h => h.TipoDisparo == td);

        if (Enum.TryParse<StatusMensagemWhatsApp>(status, out var st))
            query = query.Where(h => h.Status == st);

        var total = await query.CountAsync(ct);
        var raw = await query
            .OrderByDescending(h => h.EnviadoEm)
            .Skip((pagina - 1) * 50)
            .Take(50)
            .Select(h => new
            {
                h.Id, h.Telefone, h.NomeDestinatario,
                TipoDisparo = h.TipoDisparo.ToString(),
                h.TemplateName, h.WamId,
                Status    = h.Status.ToString(),
                h.ErroDetalhe,
                h.EnviadoEm, h.EntregueEm, h.LidoEm,
            })
            .ToListAsync(ct);

        // As datas são gravadas em UTC; converte para o horário de Brasília na exibição.
        var itens = raw.Select(h => new
        {
            h.Id, h.Telefone, h.NomeDestinatario, h.TipoDisparo, h.TemplateName, h.WamId,
            h.Status, h.ErroDetalhe,
            EnviadoEm  = ParaBrasil(h.EnviadoEm).ToString("dd/MM/yyyy HH:mm"),
            EntregueEm = h.EntregueEm.HasValue ? ParaBrasil(h.EntregueEm.Value) : (DateTime?)null,
            LidoEm     = h.LidoEm.HasValue ? ParaBrasil(h.LidoEm.Value) : (DateTime?)null,
        }).ToList();

        return Ok(new { total, pagina, itens });
    }

    // ─── Caixa de entrada (conversas) ─────────────────────────────────────────

    /// <summary>Lista as conversas (agrupadas por telefone) com última mensagem, não-lidas e
    /// se a janela de 24h (para responder com texto livre) ainda está aberta.</summary>
    [HttpGet("/api/whatsapp/conversas")]
    [Authorize]
    public async Task<IActionResult> Conversas([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, [FromQuery] string? busca, CancellationToken ct)
    {
        var brutas = await db.MensagensWhatsApp.AsNoTracking()
            .Where(m => m.EmpresaId == empresaId
                     && (localEstoqueId == null || m.LocalEstoqueId == localEstoqueId))
            .GroupBy(m => m.Telefone)
            .Select(g => new
            {
                telefone = g.Key,
                nome = g.OrderByDescending(x => x.DataHora).Select(x => x.NomeContato).FirstOrDefault(),
                ultima = g.OrderByDescending(x => x.DataHora).FirstOrDefault(),
                ultimaData = g.Max(x => x.DataHora),
                naoLidas = g.Count(x => x.Direcao == DirecaoMensagemWhatsApp.Recebida && !x.Lida),
                ultimaRecebida = g.Where(x => x.Direcao == DirecaoMensagemWhatsApp.Recebida)
                    .Max(x => (DateTime?)x.DataHora),
            })
            .OrderByDescending(c => c.ultimaData)
            .ToListAsync(ct);

        // Só o gestor vê as conversas de candidatas da admissão.
        var internos = !EhGestor ? await NumerosInternosAsync(empresaId, ct) : new HashSet<string>();

        var limite = DateTime.UtcNow.AddHours(-24);
        var conversas = brutas
            .Where(c => internos.Count == 0 || !internos.Contains(SoDigitos(c.telefone)))
            .Where(c => string.IsNullOrWhiteSpace(busca)
                || (c.nome ?? "").Contains(busca, StringComparison.OrdinalIgnoreCase)
                || c.telefone.Contains(busca))
            .Select(c => new
            {
                c.telefone, c.nome, c.ultimaData, c.naoLidas,
                ultimaMensagem = c.ultima!.Tipo == "text" || c.ultima.Texto.Length > 0
                    ? c.ultima.Texto : $"[{c.ultima.Tipo}]",
                dentroDe24h = c.ultimaRecebida.HasValue && c.ultimaRecebida.Value >= limite,
            });
        return Ok(conversas);
    }

    /// <summary>Mensagens de uma conversa (marca as recebidas como lidas).</summary>
    // Números "internos": conversas que só o gestor vê. Hoje = celulares de candidatas
    // do processo de admissão (convite/link da admissão sai pelo WhatsApp da loja e as
    // funcionárias não podem saber que estamos contratando). Guarda com e sem o 55.
    private async Task<HashSet<string>> NumerosInternosAsync(Guid empresaId, CancellationToken ct)
    {
        var cels = await db.AdmissoesProcesso.AsNoTracking()
            .Where(p => p.EmpresaId == empresaId).Select(p => p.Celular).ToListAsync(ct);
        return VariantesTelefone(cels);
    }
    internal static HashSet<string> VariantesTelefone(IEnumerable<string?> tels)
    {
        var set = new HashSet<string>();
        foreach (var t in tels)
        {
            var d = SoDigitos(t);
            if (d.Length < 10) continue;
            if (d.StartsWith("55") && d.Length >= 12) d = d[2..];
            set.Add(d); set.Add("55" + d);
        }
        return set;
    }
    private bool EhGestor => User.IsInRole("Administrador") || User.IsInRole("Gerente");
    private static string SoDigitos(string? v) => new((v ?? "").Where(char.IsDigit).ToArray());

    [HttpGet("/api/whatsapp/conversas/{telefone}/mensagens")]
    [Authorize]
    public async Task<IActionResult> MensagensConversa(string telefone, [FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        // Só o gestor abre conversas de candidatas da admissão.
        if (!EhGestor && (await NumerosInternosAsync(empresaId, ct)).Contains(SoDigitos(telefone)))
            return Ok(Array.Empty<object>());

        var msgs = await db.MensagensWhatsApp
            .Where(m => m.EmpresaId == empresaId && m.Telefone == telefone
                     && (localEstoqueId == null || m.LocalEstoqueId == localEstoqueId))
            .OrderBy(m => m.DataHora)
            .ToListAsync(ct);

        var novas = msgs.Where(m => m.Direcao == DirecaoMensagemWhatsApp.Recebida && !m.Lida).ToList();
        if (novas.Count > 0)
        {
            foreach (var m in novas) m.MarcarLida();
            await uow.SalvarAsync(ct);
        }

        return Ok(msgs.Select(m => new
        {
            m.Id, m.Texto, m.Tipo, m.NomeContato, m.DataHora,
            m.MidiaUrl, m.MidiaMime, m.MidiaNome,
            direcao = m.Direcao.ToString(),
            status = m.StatusEntrega?.ToString(),
        }));
    }

    /// <summary>Responde ao cliente com texto livre (mensagem de sessão, janela de 24h).</summary>
    [HttpPost("/api/whatsapp/conversas/{telefone}/responder")]
    [Authorize]
    public async Task<IActionResult> Responder(string telefone, [FromBody] ResponderRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId && c.LocalEstoqueId == req.LocalEstoqueId, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp não configurado." });
        if (string.IsNullOrWhiteSpace(req.Texto))
            return BadRequest(new { mensagem = "Digite a mensagem." });

        var (sucesso, wamId, erro) = await whatsAppService.EnviarTexto(
            cfg.PhoneNumberId, cfg.AccessToken, telefone, req.Texto);
        if (!sucesso)
            return StatusCode(502, new { mensagem = $"Falha ao enviar: {erro}. " +
                "Fora da janela de 24h só é possível enviar template." });

        var nome = await db.MensagensWhatsApp
            .Where(m => m.Telefone == telefone && m.NomeContato != null)
            .Select(m => m.NomeContato).FirstOrDefaultAsync(ct);

        db.MensagensWhatsApp.Add(MensagemWhatsApp.Enviar(req.EmpresaId, telefone, nome, req.Texto, wamId, localEstoqueId: req.LocalEstoqueId));
        await uow.SalvarAsync(ct);
        return Ok(new { wamId });
    }

    /// <summary>Responde com uma mídia (foto/documento) anexada.</summary>
    [HttpPost("/api/whatsapp/conversas/{telefone}/responder-midia")]
    [Authorize]
    public async Task<IActionResult> ResponderMidia(
        string telefone, [FromForm] Guid empresaId, [FromForm] IFormFile arquivo,
        [FromForm] string? legenda, [FromForm] Guid? localEstoqueId, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == empresaId && c.LocalEstoqueId == localEstoqueId, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp não configurado." });
        if (arquivo is null || arquivo.Length == 0)
            return BadRequest(new { mensagem = "Selecione um arquivo." });

        using var ms = new MemoryStream();
        await arquivo.CopyToAsync(ms, ct);
        var bytes = ms.ToArray();
        var mime = arquivo.ContentType ?? "application/octet-stream";
        var tipo = mime.StartsWith("image/") ? "image"
                 : mime.StartsWith("audio/") ? "audio"
                 : mime.StartsWith("video/") ? "video" : "document";

        var (sucesso, wamId, erro) = await whatsAppService.EnviarMidia(
            cfg.PhoneNumberId, cfg.AccessToken, telefone, bytes, mime, tipo, legenda, arquivo.FileName);
        if (!sucesso)
            return StatusCode(502, new { mensagem = $"Falha ao enviar: {erro}" });

        // Salva uma cópia local para exibir na thread.
        var dir = Path.Combine("wwwroot", "uploads", "whatsapp");
        Directory.CreateDirectory(dir);
        var ext = Path.GetExtension(arquivo.FileName);
        var nomeArquivo = $"{Guid.NewGuid()}{ext}";
        await System.IO.File.WriteAllBytesAsync(Path.Combine(dir, nomeArquivo), bytes, ct);

        var nome = await db.MensagensWhatsApp
            .Where(m => m.Telefone == telefone && m.NomeContato != null)
            .Select(m => m.NomeContato).FirstOrDefaultAsync(ct);

        var msg = MensagemWhatsApp.Enviar(empresaId, telefone, nome, legenda ?? "", wamId, tipo, localEstoqueId);
        msg.DefinirMidia($"/uploads/whatsapp/{nomeArquivo}", mime, arquivo.FileName);
        db.MensagensWhatsApp.Add(msg);
        await uow.SalvarAsync(ct);
        return Ok(new { wamId });
    }

    /// <summary>Envia um template aprovado numa conversa (usado quando a janela de 24h expirou).</summary>
    [HttpPost("/api/whatsapp/conversas/{telefone}/responder-template")]
    [Authorize]
    public async Task<IActionResult> ResponderTemplate(
        string telefone, [FromBody] ResponderTemplateRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId && c.LocalEstoqueId == req.LocalEstoqueId, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp não configurado." });

        // Variáveis: usa as enviadas; senão resolve pelo mapeamento (VariaveisJson) do
        // template a partir do nome do contato — evita o erro 132000 (nº de params)
        // em templates com {{1}} (ex.: "Ola {{1}}, tudo bem?") ao iniciar conversa.
        var variaveis = req.Variaveis?.ToList() is { Count: > 0 } vs
            ? vs
            : await ResolverVariaveisTemplateAsync(req.EmpresaId, req.TemplateName, req.Nome, telefone, ct);

        var (sucesso, wamId, erro) = await whatsAppService.EnviarTemplate(
            cfg.PhoneNumberId, cfg.AccessToken, telefone, req.TemplateName,
            req.Idioma ?? "pt_BR", variaveis);
        if (!sucesso)
            return StatusCode(502, new { mensagem = $"Falha ao enviar template: {erro}" });

        var nome = req.Nome ?? await db.MensagensWhatsApp
            .Where(m => m.Telefone == telefone && m.NomeContato != null)
            .Select(m => m.NomeContato).FirstOrDefaultAsync(ct);
        db.MensagensWhatsApp.Add(MensagemWhatsApp.Enviar(
            req.EmpresaId, telefone, nome, $"📋 Template: {req.TemplateName}", wamId, localEstoqueId: req.LocalEstoqueId));
        await uow.SalvarAsync(ct);
        return Ok(new { wamId });
    }

    private static readonly JsonSerializerOptions _jsonVarsCI = new() { PropertyNameCaseInsensitive = true };

    /// <summary>
    /// Resolve as variáveis de um template (pelo mapeamento VariaveisJson) a partir do
    /// nome do contato, quando o chamador não as informou. Assim um template com {{1}}
    /// (ex.: primeiro nome) recebe o valor certo e não estoura o erro 132000 da Meta.
    /// </summary>
    private async Task<List<string>> ResolverVariaveisTemplateAsync(
        Guid empresaId, string templateName, string? nome, string telefone, CancellationToken ct)
    {
        var varsJson = await db.TemplatesWhatsAppMensagem.AsNoTracking()
            .Where(t => t.EmpresaId == empresaId && t.NomeMeta == templateName)
            .Select(t => t.VariaveisJson).FirstOrDefaultAsync(ct);
        if (string.IsNullOrWhiteSpace(varsJson)) return [];

        // Nome de contexto: informado > salvo nas mensagens > "cliente".
        var nomeCtx = nome;
        if (string.IsNullOrWhiteSpace(nomeCtx))
            nomeCtx = await db.MensagensWhatsApp
                .Where(m => m.Telefone == telefone && m.NomeContato != null)
                .Select(m => m.NomeContato).FirstOrDefaultAsync(ct);
        nomeCtx = string.IsNullOrWhiteSpace(nomeCtx) ? "cliente" : nomeCtx.Trim();
        var primeiro = nomeCtx.Split(' ', StringSplitOptions.RemoveEmptyEntries).FirstOrDefault() ?? nomeCtx;

        var ctx = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            ["nome"] = nomeCtx, ["nome_completo"] = nomeCtx, ["primeiro_nome"] = primeiro,
        };
        try
        {
            var maps = JsonSerializer.Deserialize<List<VariavelMapDto>>(varsJson, _jsonVarsCI) ?? [];
            // Campo desconhecido cai no primeiro nome (valor não-vazio; a Meta rejeita param vazio).
            return maps.OrderBy(v => v.Posicao)
                .Select(v => v.Campo is not null && ctx.TryGetValue(v.Campo, out var val)
                             && !string.IsNullOrWhiteSpace(val) ? val : primeiro)
                .ToList();
        }
        catch { return []; }
    }

    /// <summary>Envia a mensagem interativa de catálogo (catálogo conectado ao número).</summary>
    [HttpPost("/api/whatsapp/conversas/{telefone}/enviar-catalogo")]
    [Authorize]
    public async Task<IActionResult> EnviarCatalogo(
        string telefone, [FromBody] ResponderRequest req, CancellationToken ct)
    {
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.EmpresaId == req.EmpresaId && c.LocalEstoqueId == req.LocalEstoqueId, ct);
        if (cfg?.PhoneNumberId is null || cfg.AccessToken is null)
            return BadRequest(new { mensagem = "WhatsApp não configurado." });

        var body = string.IsNullOrWhiteSpace(req.Texto)
            ? "🌿 Confira nosso catálogo de produtos naturais! Toque em *Ver catálogo* abaixo."
            : req.Texto;

        // Sem thumbnail fixo: a Meta usa o primeiro produto do catálogo conectado.
        // (Requer que o catálogo tenha produtos aprovados/disponíveis para WhatsApp.)
        var (sucesso, wamId, erro) = await whatsAppService.EnviarCatalogo(
            cfg.PhoneNumberId, cfg.AccessToken, telefone, body, null);
        if (!sucesso)
            return StatusCode(502, new { mensagem = $"Falha ao enviar catálogo: {erro}. " +
                "Confirme que o catálogo está conectado ao número no WhatsApp Manager." });

        var nome = await db.MensagensWhatsApp
            .Where(m => m.Telefone == telefone && m.NomeContato != null)
            .Select(m => m.NomeContato).FirstOrDefaultAsync(ct);
        db.MensagensWhatsApp.Add(MensagemWhatsApp.Enviar(req.EmpresaId, telefone, nome, "📖 Catálogo enviado", wamId, localEstoqueId: req.LocalEstoqueId));
        await uow.SalvarAsync(ct);
        return Ok(new { wamId });
    }

    /// <summary>Total de mensagens recebidas não lidas (para o badge do menu).</summary>
    [HttpGet("/api/whatsapp/conversas/nao-lidas")]
    [Authorize]
    public async Task<IActionResult> NaoLidas([FromQuery] Guid empresaId, [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var internos = !EhGestor
            ? (await NumerosInternosAsync(empresaId, ct)).ToList() : new List<string>();
        var total = await db.MensagensWhatsApp.CountAsync(
            m => m.EmpresaId == empresaId
              && (localEstoqueId == null || m.LocalEstoqueId == localEstoqueId)
              && m.Direcao == DirecaoMensagemWhatsApp.Recebida && !m.Lida
              && (internos.Count == 0 || !internos.Contains(m.Telefone)), ct);
        return Ok(new { total });
    }

    // ─── Números bloqueados ─────────────────────────────────────────────────────
    [HttpGet("/api/whatsapp/bloqueados")]
    [Authorize]
    public async Task<IActionResult> ListarBloqueados([FromQuery] Guid empresaId,
        [FromQuery] Guid? localEstoqueId, CancellationToken ct)
    {
        var q = db.NumerosBloqueadosWhatsApp.AsNoTracking().Where(n => n.EmpresaId == empresaId);
        if (localEstoqueId.HasValue)
            q = q.Where(n => n.LocalEstoqueId == null || n.LocalEstoqueId == localEstoqueId);
        var lista = await q.OrderByDescending(n => n.CriadoEm)
            .Select(n => new { n.Id, n.Telefone, n.Motivo, n.LocalEstoqueId, n.CriadoEm }).ToListAsync(ct);
        return Ok(lista);
    }

    [HttpPost("/api/whatsapp/bloqueados")]
    [Authorize]
    public async Task<IActionResult> BloquearNumero([FromBody] BloquearNumeroRequest req, CancellationToken ct)
    {
        var tel = new string((req.Telefone ?? "").Where(char.IsDigit).ToArray());
        if (tel.Length < 8) return BadRequest(new { mensagem = "Telefone inválido." });
        var jaExiste = await db.NumerosBloqueadosWhatsApp.AnyAsync(n =>
            n.EmpresaId == req.EmpresaId && n.Telefone == tel && n.LocalEstoqueId == req.LocalEstoqueId, ct);
        if (jaExiste) return Ok(new { mensagem = "Número já estava bloqueado." });
        db.NumerosBloqueadosWhatsApp.Add(
            Domain.WhatsApp.Entities.NumeroBloqueadoWhatsApp.Criar(req.EmpresaId, req.LocalEstoqueId, tel, req.Motivo));
        await uow.SalvarAsync(ct);
        return Ok(new { mensagem = "Número bloqueado." });
    }

    [HttpDelete("/api/whatsapp/bloqueados/{id:guid}")]
    [Authorize]
    public async Task<IActionResult> DesbloquearNumero(Guid id, CancellationToken ct)
    {
        var n = await db.NumerosBloqueadosWhatsApp.FirstOrDefaultAsync(x => x.Id == id, ct);
        if (n is null) return NotFound();
        db.NumerosBloqueadosWhatsApp.Remove(n);
        await uow.SalvarAsync(ct);
        return NoContent();
    }

    // ─── Webhook Meta ─────────────────────────────────────────────────────────

    /// <summary>
    /// Verificação do webhook pela Meta (GET).
    /// A Meta envia hub.mode=subscribe, hub.verify_token e hub.challenge.
    /// </summary>
    [HttpGet("/api/whatsapp/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> WebhookVerify(
        [FromQuery(Name = "hub.mode")]         string mode,
        [FromQuery(Name = "hub.verify_token")] string verifyToken,
        [FromQuery(Name = "hub.challenge")]    string challenge)
    {
        // Procura qualquer empresa com este verify token
        var cfg = await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
            .FirstOrDefaultAsync(c => c.WebhookVerifyToken == verifyToken && c.Ativo);

        if (cfg is null || mode != "subscribe")
            return Forbid();

        return Content(challenge, "text/plain");
    }

    /// <summary>
    /// Recebe notificações de status de mensagens da Meta (POST).
    /// Atualiza Entregue/Lido no histórico.
    /// </summary>
    [HttpPost("/api/whatsapp/webhook")]
    [AllowAnonymous]
    public async Task<IActionResult> WebhookReceber(CancellationToken ct)
    {
        string body;
        using (var sr = new System.IO.StreamReader(Request.Body))
            body = await sr.ReadToEndAsync(ct);

        // Verifica a assinatura HMAC da Meta (X-Hub-Signature-256) contra o App Secret.
        // Só bloqueia quando o segredo está configurado (senão, não quebra o webhook em produção
        // até o segredo ser cadastrado nos drop-ins systemd). Config: WhatsApp:AppSecret.
        var appSecret = config["WhatsApp:AppSecret"];
        if (!string.IsNullOrWhiteSpace(appSecret))
        {
            var assinatura = Request.Headers["X-Hub-Signature-256"].FirstOrDefault();
            var esperado = "sha256=" + Convert.ToHexString(
                System.Security.Cryptography.HMACSHA256.HashData(
                    System.Text.Encoding.UTF8.GetBytes(appSecret),
                    System.Text.Encoding.UTF8.GetBytes(body))).ToLowerInvariant();
            var ok = assinatura is not null && System.Security.Cryptography.CryptographicOperations.FixedTimeEquals(
                System.Text.Encoding.UTF8.GetBytes(assinatura), System.Text.Encoding.UTF8.GetBytes(esperado));
            if (!ok) return Unauthorized();
        }

        // Mensagens de texto recebidas que devem acionar o atendimento por IA (após salvar).
        var atendimentosIa = new List<(ConfiguracaoWhatsAppMensagem cfg, string de, string? nome, string texto)>();
        // Respostas de boas-vindas (primeiro contato) a enviar após salvar. jaSaudados evita
        // enviar duas vezes quando o cliente manda várias mensagens no mesmo lote do webhook.
        var boasVindas = new List<(ConfiguracaoWhatsAppMensagem cfg, string de, string? nome)>();
        var jaSaudados = new HashSet<string>();

        try
        {
            using var doc = JsonDocument.Parse(body);
            var entry = doc.RootElement.GetProperty("entry");
            foreach (var e in entry.EnumerateArray())
            {
                var changes = e.GetProperty("changes");
                foreach (var ch in changes.EnumerateArray())
                {
                    var value = ch.GetProperty("value");

                    // Status das mensagens que ENVIAMOS (entregue/lido/falhou).
                    if (value.TryGetProperty("statuses", out var statuses))
                    {
                        foreach (var s in statuses.EnumerateArray())
                        {
                            var wamId  = s.GetProperty("id").GetString();
                            var status = s.GetProperty("status").GetString();

                            var historico = await db.HistoricosMensagensWhatsApp
                                .FirstOrDefaultAsync(h => h.WamId == wamId, ct);
                            if (historico is not null)
                                switch (status)
                                {
                                    case "delivered": historico.MarcarEntregue(); break;
                                    case "read":      historico.MarcarLida();     break;
                                    case "failed":
                                        var erros = s.TryGetProperty("errors", out var errsEl)
                                            ? errsEl.GetRawText() : "erro Meta";
                                        historico.MarcarFalha(erros);
                                        break;
                                }

                            // Também atualiza o tique das respostas da caixa de entrada.
                            var msgEnviada = await db.MensagensWhatsApp
                                .FirstOrDefaultAsync(x => x.WamId == wamId, ct);
                            if (msgEnviada is not null)
                                msgEnviada.AtualizarStatusEntrega(status switch
                                {
                                    "delivered" => StatusEntregaWhatsApp.Entregue,
                                    "read"      => StatusEntregaWhatsApp.Lida,
                                    "failed"    => StatusEntregaWhatsApp.Falhou,
                                    _           => StatusEntregaWhatsApp.Enviada,
                                });
                        }
                    }

                    // Mensagens que os clientes ENVIARAM (caixa de entrada).
                    if (value.TryGetProperty("messages", out var messages))
                    {
                        // Empresa + token do número que recebeu (pelo phone_number_id).
                        var phoneNumberId = value.TryGetProperty("metadata", out var meta)
                            && meta.TryGetProperty("phone_number_id", out var pnid)
                            ? pnid.GetString() : null;
                        var cfg = phoneNumberId is null ? null
                            : await db.ConfiguracoesWhatsAppMensagem.AsNoTracking()
                                .FirstOrDefaultAsync(c => c.PhoneNumberId == phoneNumberId, ct);
                        if (cfg is null) continue;
                        var empresaId = cfg.EmpresaId;
                        var localEstoqueId = cfg.LocalEstoqueId;

                        // Números bloqueados (geral ou desta loja) — mensagens deles são ignoradas.
                        var bloqueados = (await db.NumerosBloqueadosWhatsApp.AsNoTracking()
                            .Where(n => n.EmpresaId == empresaId
                                && (n.LocalEstoqueId == null || n.LocalEstoqueId == localEstoqueId))
                            .Select(n => n.Telefone).ToListAsync(ct)).ToHashSet();

                        // Nome do contato (perfil do cliente).
                        string? nome = null;
                        if (value.TryGetProperty("contacts", out var contacts) && contacts.GetArrayLength() > 0
                            && contacts[0].TryGetProperty("profile", out var prof)
                            && prof.TryGetProperty("name", out var nm))
                            nome = nm.GetString();

                        foreach (var m in messages.EnumerateArray())
                        {
                            var wamId = m.TryGetProperty("id", out var idEl) ? idEl.GetString() : null;
                            if (wamId != null && await db.MensagensWhatsApp.AnyAsync(x => x.WamId == wamId, ct))
                                continue;

                            var from = m.TryGetProperty("from", out var fromEl) ? fromEl.GetString() ?? "" : "";
                            // Número bloqueado → ignora a mensagem (compara só dígitos).
                            var fromDig = new string(from.Where(char.IsDigit).ToArray());
                            if (bloqueados.Contains(fromDig)) continue;

                            // Primeiro contato: se não há histórico anterior com este número e a
                            // resposta de boas-vindas está ativa, agenda o envio (uma vez só).
                            if (cfg.EnviarBoasVindas && !string.IsNullOrWhiteSpace(cfg.MensagemBoasVindas)
                                && jaSaudados.Add(from))
                            {
                                var jaConversou = await db.MensagensWhatsApp.AsNoTracking().AnyAsync(x =>
                                    x.EmpresaId == empresaId && x.Telefone == from
                                    && (localEstoqueId == null || x.LocalEstoqueId == localEstoqueId), ct);
                                if (!jaConversou)
                                    boasVindas.Add((cfg, from, nome));
                            }
                            var tipo = m.TryGetProperty("type", out var tpEl) ? tpEl.GetString() ?? "text" : "text";
                            var dataHora = m.TryGetProperty("timestamp", out var tsEl)
                                && long.TryParse(tsEl.GetString(), out var ts)
                                ? DateTimeOffset.FromUnixTimeSeconds(ts).UtcDateTime
                                : DateTime.UtcNow;

                            var msg = MensagemWhatsApp.Receber(empresaId, from, nome, "", tipo, wamId, dataHora, localEstoqueId);

                            if (tipo == "text" && m.TryGetProperty("text", out var txtEl)
                                && txtEl.TryGetProperty("body", out var bodyEl))
                            {
                                var textoCliente = bodyEl.GetString() ?? "";
                                msg = MensagemWhatsApp.Receber(empresaId, from, nome,
                                    textoCliente, tipo, wamId, dataHora, localEstoqueId);
                                if (cfg.IaAtendimentoAtiva && !string.IsNullOrWhiteSpace(textoCliente))
                                    atendimentosIa.Add((cfg, from, nome, textoCliente));
                            }
                            else if (m.TryGetProperty(tipo, out var midiaEl) && cfg.AccessToken is not null)
                            {
                                // Mídia: legenda + baixa o arquivo e salva em /uploads/whatsapp.
                                var legenda = midiaEl.TryGetProperty("caption", out var capEl) ? capEl.GetString() : null;
                                var nomeArq = midiaEl.TryGetProperty("filename", out var fnEl) ? fnEl.GetString() : null;
                                msg = MensagemWhatsApp.Receber(empresaId, from, nome,
                                    legenda ?? "", tipo, wamId, dataHora, localEstoqueId);

                                if (midiaEl.TryGetProperty("id", out var midIdEl) && midIdEl.GetString() is { } midId)
                                {
                                    var (bytes, mime) = await whatsAppService.BaixarMidia(midId, cfg.AccessToken);
                                    if (bytes is not null)
                                    {
                                        var dir = Path.Combine("wwwroot", "uploads", "whatsapp");
                                        Directory.CreateDirectory(dir);
                                        var ext = ExtensaoPorMime(mime, tipo);
                                        var arquivo = $"{Guid.NewGuid()}{ext}";
                                        await System.IO.File.WriteAllBytesAsync(Path.Combine(dir, arquivo), bytes, ct);
                                        msg.DefinirMidia($"/uploads/whatsapp/{arquivo}", mime, nomeArq);
                                    }
                                }
                            }
                            else if (tipo != "text")
                            {
                                msg = MensagemWhatsApp.Receber(empresaId, from, nome, $"[{tipo}]", tipo, wamId, dataHora, localEstoqueId);
                            }

                            db.MensagensWhatsApp.Add(msg);
                        }
                    }
                }
            }
            await uow.SalvarAsync(ct);

            // Boas-vindas de primeiro contato (independe da IA): envia a mensagem fixa e registra
            // na caixa de entrada como mensagem enviada pela loja.
            foreach (var b in boasVindas)
            {
                if (string.IsNullOrWhiteSpace(b.cfg.PhoneNumberId) || string.IsNullOrWhiteSpace(b.cfg.AccessToken)) continue;
                var (ok, wamId, _) = await whatsAppService.EnviarTexto(
                    b.cfg.PhoneNumberId, b.cfg.AccessToken, b.de, b.cfg.MensagemBoasVindas!);
                if (ok)
                    db.MensagensWhatsApp.Add(MensagemWhatsApp.Enviar(
                        b.cfg.EmpresaId, b.de, b.nome, b.cfg.MensagemBoasVindas!, wamId,
                        localEstoqueId: b.cfg.LocalEstoqueId));
            }
            if (boasVindas.Count > 0) await uow.SalvarAsync(ct);

            // Atendimento por IA: responde e monta o pedido para cada mensagem recebida.
            foreach (var a in atendimentosIa)
                await iaAtendente.AtenderAsync(a.cfg, a.de, a.nome, a.texto, ct);
        }
        catch { /* webhook nunca pode retornar erro para Meta */ }

        return Ok();
    }

    private static string ExtensaoPorMime(string? mime, string tipo)
    {
        var baseMime = (mime ?? "").Split(';')[0].Trim().ToLowerInvariant();
        return baseMime switch
        {
            "image/jpeg" => ".jpg",
            "image/png"  => ".png",
            "image/webp" => ".webp",
            "audio/ogg"  => ".ogg",
            "audio/mpeg" => ".mp3",
            "audio/mp4"  => ".m4a",
            "video/mp4"  => ".mp4",
            "application/pdf" => ".pdf",
            _ => tipo == "image" ? ".jpg" : tipo == "audio" ? ".ogg" : ".bin"
        };
    }
}

public record SalvarConfigWhatsAppRequest(
    string? PhoneNumberId, string? AccessToken, string? BusinessAccountId,
    string? WebhookVerifyToken, string? AppId, bool Ativo,
    bool EnviarAniversario, bool EnviarPromocoes, bool EnviarNovidades,
    int HoraDisparo = 8, bool IaAtendimentoAtiva = false,
    bool EnviarResumoDiario = false, string? TelefoneResumoDiario = null,
    bool EnviarBoasVindas = false, string? MensagemBoasVindas = null);

public record SalvarConfigCatalogoRequest(
    Guid EmpresaId, string? PhoneNumberId, string? AccessToken,
    string? CatalogId, string? NumeroWhatsApp, bool Ativo = false,
    Guid? LocalEstoqueId = null);

public record CriarTemplateWhatsAppRequest(
    string NomeMeta, string TipoDisparo, string? Idioma = "pt_BR",
    string? VariaveisJson = null, string? ExemploTexto = null);

public record EnviarMensagemRequest(
    Guid EmpresaId, string Telefone, string NomeDestinatario, string TemplateName,
    string TipoDisparo = "Personalizado", Guid? ClienteId = null,
    string? Idioma = "pt_BR", IEnumerable<string>? Variaveis = null,
    string? HeaderImageUrl = null, Guid? LocalEstoqueId = null);

public record CriarTemplatePromocaoRequest(Guid EmpresaId, string? Nome = null);

public record CriarTemplateCustomRequest(
    Guid EmpresaId, string Nome, string Corpo, string? Categoria = "UTILITY",
    IEnumerable<string>? Exemplos = null, bool ComImagem = false,
    string? ImagemBase64 = null);

public record CriarTemplateDeArteRequest(
    Guid EmpresaId, Guid ArteId, string TipoDisparo, string Nome, string Corpo,
    IEnumerable<string>? Exemplos = null, string? VariaveisJson = null);

public record ResponderRequest(Guid EmpresaId, string Texto, Guid? LocalEstoqueId = null);
public record BloquearNumeroRequest(Guid EmpresaId, string Telefone, Guid? LocalEstoqueId = null, string? Motivo = null);

public record ResponderTemplateRequest(
    Guid EmpresaId, string TemplateName, string? Idioma = "pt_BR",
    IEnumerable<string>? Variaveis = null, string? Nome = null, Guid? LocalEstoqueId = null);

// Mapeamento posição→campo do VariaveisJson do template (ex.: {"posicao":1,"campo":"primeiro_nome"}).
public record VariavelMapDto(int Posicao, string? Campo);
