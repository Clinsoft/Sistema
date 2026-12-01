using Microsoft.AspNetCore.Authorization;
using Microsoft.AspNetCore.Mvc;
using Microsoft.EntityFrameworkCore;
using Sistema.Domain.Estoque.Entities;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Domain.Fiscal.Interfaces;
using Sistema.Domain.Shared.Interfaces;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Fiscal;

namespace Sistema.API.Controllers.Fiscal;

[ApiController]
[Route("api/fiscal/notas")]
[Authorize]
public class NotasFiscaisController(
    INotaFiscalRepository repo,
    IConfiguracaoFiscalRepository configRepo,
    INFeTransmissaoService transmissaoService,
    IDanfeService danfe,
    SistemaDbContext db,
    IUnitOfWork uow) : ControllerBase
{
    [HttpGet]
    public async Task<IActionResult> Listar([FromQuery] Guid empresaId,
        [FromQuery] DateTime inicio, [FromQuery] DateTime fim, CancellationToken ct)
    {
        var notas = await repo.ListarPorPeriodoAsync(empresaId, inicio, fim, ct);
        // Número da venda de origem (para localizar a nota pelo cupom do PDV).
        var vendaIds = notas.Where(n => n.VendaId.HasValue).Select(n => n.VendaId!.Value).Distinct().ToList();
        var vendaNumeros = await db.Vendas.AsNoTracking()
            .Where(v => vendaIds.Contains(v.Id))
            .Select(v => new { v.Id, v.Numero })
            .ToDictionaryAsync(v => v.Id, v => v.Numero, ct);
        return Ok(notas.Select(n => new
        {
            n.Id, n.Modelo, n.Serie, n.Numero, n.ChaveAcesso,
            Status = n.Status.ToString(),
            n.DataEmissao, n.NomeDestinatario, n.TotalNota,
            vendaNumero = n.VendaId.HasValue && vendaNumeros.TryGetValue(n.VendaId.Value, out var vn) ? vn : null
        }));
    }

    [HttpGet("{id:guid}")]
    public async Task<IActionResult> Obter(Guid id, CancellationToken ct)
    {
        var nota = await repo.ObterComItensAsync(id, ct);
        return nota is null ? NotFound() : Ok(nota);
    }

    /// <summary>Retorna o XML da nota para enviar ao cliente/fornecedor. Quando autorizada,
    /// monta o <c>nfeProc</c> (NF-e assinada + protocolo de autorização) — o XML "completo"
    /// que o destinatário importa. Caso contrário, devolve o XML assinado enviado.</summary>
    [HttpGet("{id:guid}/xml")]
    public async Task<IActionResult> ObterXml(Guid id, CancellationToken ct)
    {
        var nota = await repo.ObterPorIdAsync(id, ct);
        if (nota is null) return NotFound();
        if (nota.XmlEnvio is null) return NotFound(new { mensagem = "XML não disponível para esta nota." });

        var xml = MontarNfeProc(nota);
        var nome = $"NFe_{new string((nota.ChaveAcesso ?? id.ToString()).Where(char.IsLetterOrDigit).ToArray())}.xml";
        return File(System.Text.Encoding.UTF8.GetBytes(xml), "application/xml", nome);
    }

    /// <summary>Monta o nfeProc (NFe + protNFe) a partir do XML enviado e do retorno da SEFAZ.</summary>
    private static string MontarNfeProc(Domain.Fiscal.Entities.NotaFiscal nota)
    {
        var nfe = ExtrairElemento(nota.XmlEnvio, "NFe");
        var prot = nota.XmlRetorno is null ? null : ExtrairElemento(nota.XmlRetorno, "protNFe");
        if (nfe is not null && prot is not null)
            return "<?xml version=\"1.0\" encoding=\"UTF-8\"?>"
                 + "<nfeProc versao=\"4.00\" xmlns=\"http://www.portalfiscal.inf.br/nfe\">"
                 + nfe + prot + "</nfeProc>";
        return nota.XmlEnvio!;
    }

    /// <summary>Extrai "&lt;tag ...&gt;...&lt;/tag&gt;" de um XML (primeira ocorrência).</summary>
    private static string? ExtrairElemento(string xml, string tag)
    {
        var ini = xml.IndexOf("<" + tag, StringComparison.Ordinal);
        if (ini < 0) return null;
        var fecha = "</" + tag + ">";
        var fim = xml.IndexOf(fecha, ini, StringComparison.Ordinal);
        if (fim < 0) return null;
        return xml.Substring(ini, fim - ini + fecha.Length);
    }

    /// <summary>Retorna o DANFE (PDF) da nota — para imprimir/enviar junto com a mercadoria.</summary>
    [HttpGet("{id:guid}/danfe")]
    public async Task<IActionResult> ObterDanfe(Guid id, CancellationToken ct)
    {
        var nota = await repo.ObterComItensAsync(id, ct);
        if (nota is null) return NotFound();
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == nota.EmpresaId, ct);
        if (empresa is null) return NotFound(new { mensagem = "Empresa não encontrada." });

        var pdf = danfe.GerarDanfe(nota, empresa);
        var nome = $"DANFE_{new string((nota.ChaveAcesso ?? id.ToString()).Where(char.IsLetterOrDigit).ToArray())}.pdf";
        return File(pdf, "application/pdf", nome);
    }

    /// <summary>
    /// Cria NF-e em digitação a partir de uma venda existente.
    /// A transmissão SEFAZ é feita separadamente via POST /{id}/transmitir.
    /// </summary>
    [HttpPost("de-venda/{vendaId:guid}")]
    public async Task<IActionResult> CriarDeVenda(Guid vendaId, [FromBody] CriarNFDeVendaRequest req, CancellationToken ct)
    {
        var venda = await db.Vendas.Include(v => v.Itens).Include(v => v.Pagamentos)
            .FirstOrDefaultAsync(v => v.Id == vendaId, ct)
            ?? throw new KeyNotFoundException("Venda não encontrada.");

        if (venda.Status != Domain.Vendas.Entities.StatusVenda.Finalizada)
            throw new InvalidOperationException("Só é possível emitir NF de venda finalizada.");

        var config = await configRepo.ObterPorEmpresaAsync(venda.EmpresaId, ct)
            ?? throw new InvalidOperationException("Configuração fiscal não encontrada para a empresa.");

        var modelo = req.Modelo == "65" ? ModeloNF.NFCe : ModeloNF.NFe;
        var numero = modelo == ModeloNF.NFe
            ? config.AvancarNumeracaoNFe()
            : config.AvancarNumeracaoNFCe();

        var nota = NotaFiscal.Criar(venda.EmpresaId, modelo, config.SerieNFe, numero,
            NaturezaOperacao.VendaConsumidor, venda.ClienteId, vendaId: vendaId);

        // Destinatário do cliente se informado
        if (venda.ClienteId.HasValue)
        {
            var cliente = await db.Clientes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == venda.ClienteId, ct);
            if (cliente is not null)
                nota.DefinirDestinatario(cliente.CpfCnpj ?? "", cliente.Nome, cliente.Email);
        }

        // Itens — carrega produtos e suas unidades de medida
        var produtoIds = venda.Itens.Select(i => i.ProdutoId).ToList();
        var produtos = await db.Produtos.AsNoTracking()
            .Where(p => produtoIds.Contains(p.Id))
            .ToListAsync(ct);

        var unidadeIds = produtos.Select(p => p.UnidadeMedidaId).Distinct().ToList();
        var unidades = await db.UnidadesMedida.AsNoTracking()
            .Where(u => unidadeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, ct);

        int numItem = 1;
        foreach (var item in venda.Itens)
        {
            var produto = produtos.FirstOrDefault(p => p.Id == item.ProdutoId);
            var cfop = produto?.Cfop ?? (config.Regime == RegimeTributario.SimplesNacional ? "5102" : "5102");

            // Unidade de medida real do produto
            var um = produto is not null && unidades.TryGetValue(produto.UnidadeMedidaId, out var u) ? u : null;
            var siglaMedida = um?.Sigla ?? "UN";
            var pesavel = um?.Pesavel ?? false;

            var itemNF = ItemNotaFiscal.Criar(
                nota.Id, numItem++,
                produto?.Codigo ?? item.ProdutoId.ToString()[..8],
                item.Descricao, cfop, siglaMedida,
                item.Quantidade, item.PrecoUnitario,
                ncm: produto?.Ncm, cest: produto?.Cest, produtoId: item.ProdutoId,
                pesavel: pesavel);

            // Calcular impostos conforme regime
            if (config.Regime == RegimeTributario.SimplesNacional)
                itemNF.CalcularImpostos(null, produto?.CsosnIcms ?? "400", 0,
                    produto?.CstPisCofins ?? "07", 0, 0);
            else
                itemNF.CalcularImpostos(produto?.CstIcms ?? "000", null, produto?.AliquotaIcms ?? 0,
                    produto?.CstPisCofins ?? "01", produto?.AliquotaPis ?? 0.65m,
                    produto?.AliquotaCofins ?? 3m);

            nota.AdicionarItem(itemNF);
        }

        configRepo.Atualizar(config);
        await repo.AdicionarAsync(nota, ct);
        await uow.SalvarAsync(ct);

        return Ok(new
        {
            nota.Id, nota.Numero, nota.Serie, nota.Modelo,
            Status = nota.Status.ToString(), nota.TotalNota,
            aviso = "Nota em digitação. Use POST /transmitir para enviar à SEFAZ."
        });
    }

    /// <summary>
    /// Gera e assina o XML, transmite para a SEFAZ e registra o resultado.
    /// </summary>
    [HttpPost("{id:guid}/transmitir")]
    [Authorize(Roles = "Administrador,Financeiro,Contador")]
    public async Task<IActionResult> Transmitir(Guid id, [FromBody] TransmitirNFeRequest? req, CancellationToken ct)
    {
        var nota = await repo.ObterComItensAsync(id, ct)
            ?? throw new KeyNotFoundException("Nota não encontrada.");

        if (nota.Status != StatusNF.EmDigitacao)
            throw new InvalidOperationException($"Nota com status '{nota.Status}' não pode ser transmitida.");

        var config = await configRepo.ObterPorEmpresaAsync(nota.EmpresaId, ct)
            ?? throw new InvalidOperationException("Configuração fiscal não encontrada.");

        if (config.CertificadoPfxBase64 is null)
            throw new InvalidOperationException("Certificado digital A1 não configurado. Acesse Configurações → Fiscal.");

        var empresa = await db.Empresas.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == nota.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        // Pagamentos: informados no request ou padrão dinheiro pelo total da nota
        var pagamentos = req?.Pagamentos?.Count > 0
            ? req.Pagamentos.Select(p => (p.TPag, p.VPag)).ToList()
            : new List<(string, decimal)> { ("01", nota.TotalNota) };

        // 1. Gerar e assinar XML
        var (xmlAssinado, chave44) = NFeXmlBuilder.GerarXmlAssinado(
            nota, empresa, config,
            pagamentos,
            req?.InformacoesAdicionais);

        nota.RegistrarTransmissao(chave44, xmlAssinado);

        // 2. Transmitir para SEFAZ
        var resultado = await transmissaoService.TransmitirAsync(xmlAssinado, config, ct);

        if (resultado.Autorizada)
            nota.RegistrarAutorizacao(resultado.Protocolo!, resultado.XmlRetorno ?? xmlAssinado);
        else
            nota.RegistrarRejeicao(resultado.MotivoRejeicao ?? "Rejeitada pela SEFAZ",
                resultado.XmlRetorno ?? "");

        repo.Atualizar(nota);

        // Devolução ao fornecedor: a baixa de estoque acontece SÓ agora, na autorização
        // (não na criação) — assim nota rejeitada/em digitação não mexe no estoque.
        if (resultado.Autorizada && nota.Finalidade == 4)
            await BaixarEstoqueDevolucaoAsync(nota, ct);

        await uow.SalvarAsync(ct);

        return Ok(new
        {
            nota.Id, nota.Numero, nota.ChaveAcesso, nota.Protocolo,
            Status = nota.Status.ToString(), nota.MotivoRejeicao,
            autorizada = resultado.Autorizada,
            mensagem = resultado.Autorizada
                ? "Nota autorizada pela SEFAZ."
                : $"Nota rejeitada: {resultado.MotivoRejeicao}"
        });
    }

    /// <summary>Baixa o estoque de uma devolução ao fornecedor na AUTORIZAÇÃO (saída dos
    /// itens no local da entrada de origem). Idempotente: não repete se já baixou.</summary>
    private async Task<bool> BaixarEstoqueDevolucaoAsync(NotaFiscal nota, CancellationToken ct)
    {
        var tag = $"DEVOL-FORN:{nota.Id}";
        if (await db.MovimentacoesEstoque.AnyAsync(m => m.DocumentoOrigem == tag, ct)) return false;

        Guid? local = nota.EntradaNFeId is Guid eid
            ? await db.EntradasNFe.Where(e => e.Id == eid).Select(e => (Guid?)e.LocalEstoqueId).FirstOrDefaultAsync(ct)
            : null;
        var itens = nota.Itens.Where(i => i.ProdutoId.HasValue).ToList();
        if (local is null || itens.Count == 0) return false;

        var prodIds = itens.Select(i => i.ProdutoId!.Value).Distinct().ToList();
        var produtos = await db.Produtos.Where(p => prodIds.Contains(p.Id)).ToListAsync(ct);
        foreach (var it in itens)
        {
            produtos.FirstOrDefault(p => p.Id == it.ProdutoId)?.AjustarEstoque(-it.Quantidade);
            db.MovimentacoesEstoque.Add(MovimentacaoEstoque.Criar(
                nota.EmpresaId, it.ProdutoId!.Value, local.Value,
                TipoMovimentacao.Saida, it.Quantidade, it.ValorUnitario,
                documentoOrigem: tag,
                observacao: "Devolução ao fornecedor (baixa na autorização)"));
        }
        await db.SaveChangesAsync(ct);
        return true;
    }

    /// <summary>Cancelar nota autorizada.</summary>
    [HttpPost("{id:guid}/cancelar")]
    [Authorize(Roles = "Administrador,Financeiro,Contador")]
    public async Task<IActionResult> Cancelar(Guid id, [FromBody] CancelarNFRequest req, CancellationToken ct)
    {
        var nota = await repo.ObterPorIdAsync(id, ct)
            ?? throw new KeyNotFoundException("Nota não encontrada.");

        if (nota.Status != StatusNF.Autorizada)
            throw new InvalidOperationException("Apenas notas autorizadas podem ser canceladas.");

        var justificativa = (req.Justificativa ?? "").Trim();
        if (justificativa.Length < 15 || justificativa.Length > 255)
            return BadRequest(new { mensagem = "A justificativa do cancelamento deve ter entre 15 e 255 caracteres." });

        if (string.IsNullOrWhiteSpace(nota.ChaveAcesso) || string.IsNullOrWhiteSpace(nota.Protocolo))
            return BadRequest(new { mensagem = "Nota sem chave/protocolo de autorização — não é possível cancelar." });

        var config = await configRepo.ObterPorEmpresaAsync(nota.EmpresaId, ct)
            ?? throw new InvalidOperationException("Configuração fiscal não encontrada.");
        if (config.CertificadoPfxBase64 is null)
            return BadRequest(new { mensagem = "Certificado digital A1 não configurado." });

        var empresa = await db.Empresas.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == nota.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        var cUF = (empresa.CodMunicipio ?? "").Length >= 2 ? empresa.CodMunicipio![..2] : "35";
        var tpAmb = config.Ambiente == Sistema.Domain.Fiscal.Entities.AmbienteFiscal.Producao ? "1" : "2";
        var cnpj = new string((empresa.Cnpj ?? "").Where(char.IsDigit).ToArray());
        var isNFCe = nota.Modelo == ModeloNF.NFCe;

        // 1. Monta e assina o evento de cancelamento (110111).
        var evento = NFeXmlBuilder.GerarEventoCancelamentoAssinado(
            nota.ChaveAcesso!, cnpj, cUF, tpAmb, nota.Protocolo!, justificativa, config);

        // 2. Transmite à SEFAZ (recepção de eventos).
        var resultado = await transmissaoService.CancelarAsync(evento, config, isNFCe, ct);

        if (!resultado.Autorizada)
            return UnprocessableEntity(new
            {
                mensagem = $"Cancelamento não homologado pela SEFAZ: {resultado.MotivoRejeicao}",
                sefaz = resultado.MotivoRejeicao
            });

        nota.Cancelar(resultado.Protocolo ?? "", justificativa);
        repo.Atualizar(nota);

        // Devolução cancelada → devolve os itens ao estoque (estorna a baixa da emissão).
        var estornou = nota.Finalidade == 4 && await EstornarEstoqueDevolucaoAsync(nota, ct);

        await uow.SalvarAsync(ct);

        return Ok(new
        {
            nota.Id, Status = nota.Status.ToString(),
            protocoloCancelamento = resultado.Protocolo,
            estoqueEstornado = estornou,
            mensagem = "Nota cancelada na SEFAZ com sucesso."
                + (estornou ? " Itens devolvidos ao estoque." : "")
        });
    }

    /// <summary>Estorna a baixa de estoque de uma devolução cancelada (devolve os itens).
    /// Usa as movimentações marcadas com o Id da nota; para notas antigas (sem marca),
    /// cai nos itens da nota, no local da entrada de origem.</summary>
    private async Task<bool> EstornarEstoqueDevolucaoAsync(NotaFiscal nota, CancellationToken ct)
    {
        var tag = $"DEVOL-FORN:{nota.Id}";
        var movs = await db.MovimentacoesEstoque
            .Where(m => m.DocumentoOrigem == tag && m.Tipo == TipoMovimentacao.Saida).ToListAsync(ct);

        List<(Guid ProdutoId, Guid Local, decimal Qtd, decimal Custo)> aEstornar;
        if (movs.Count > 0)
            aEstornar = movs.Select(m => (m.ProdutoId, m.LocalEstoqueId, m.Quantidade, m.CustoUnitario)).ToList();
        else
        {
            // Legado (movimento sem marca): estorna pelos itens da nota, no local da entrada.
            var comItens = await repo.ObterComItensAsync(nota.Id, ct);
            Guid? local = nota.EntradaNFeId is Guid eid
                ? await db.EntradasNFe.Where(e => e.Id == eid).Select(e => (Guid?)e.LocalEstoqueId).FirstOrDefaultAsync(ct)
                : null;
            if (comItens is null || local is null) return false;
            aEstornar = comItens.Itens.Where(i => i.ProdutoId.HasValue)
                .Select(i => (i.ProdutoId!.Value, local.Value, i.Quantidade, 0m)).ToList();
        }
        if (aEstornar.Count == 0) return false;

        var prodIds = aEstornar.Select(x => x.ProdutoId).Distinct().ToList();
        var produtos = await db.Produtos.Where(p => prodIds.Contains(p.Id)).ToListAsync(ct);
        foreach (var e in aEstornar)
        {
            produtos.FirstOrDefault(p => p.Id == e.ProdutoId)?.AjustarEstoque(e.Qtd);
            db.MovimentacoesEstoque.Add(MovimentacaoEstoque.Criar(
                nota.EmpresaId, e.ProdutoId, e.Local, TipoMovimentacao.Entrada, e.Qtd, e.Custo,
                documentoOrigem: $"ESTORNO-DEVOL:{nota.Id}",
                observacao: "Estorno de estoque — devolução cancelada"));
        }
        await db.SaveChangesAsync(ct);
        return true;
    }
    /// <summary>
    /// Inutiliza faixa de numeração na SEFAZ (NFeInutilizacao4) e registra o resultado.
    /// Só vale para números NUNCA autorizados — a faixa não pode conter nota Autorizada
    /// ou Cancelada (essas "usaram" o número). Rejeitadas/em digitação podem ser inutilizadas.
    /// </summary>
    [HttpPost("inutilizar")]
    [Authorize(Roles = "Administrador,Contador")]
    public async Task<IActionResult> Inutilizar(
        [FromBody] InutilizarRequest req, CancellationToken ct)
    {
        if (req.NumeroInicial > req.NumeroFinal)
            return BadRequest(new { mensagem = "Número inicial não pode ser maior que o final." });
        if (req.NumeroFinal - req.NumeroInicial > 999)
            return BadRequest(new { mensagem = "Limite de 1000 números por inutilização." });
        var just = (req.Justificativa ?? "").Trim();
        if (just.Length < 15 || just.Length > 255)
            return BadRequest(new { mensagem = "A justificativa deve ter entre 15 e 255 caracteres." });

        var modelo = req.Modelo == 55 ? ModeloNF.NFe : ModeloNF.NFCe;

        // Na faixa não pode haver número já USADO na SEFAZ (Autorizada/Cancelada).
        var notasFaixa = await db.NotasFiscais.Where(n =>
            n.EmpresaId == req.EmpresaId && n.Modelo == modelo && n.Serie == req.Serie &&
            n.Numero >= req.NumeroInicial && n.Numero <= req.NumeroFinal).ToListAsync(ct);
        if (notasFaixa.Any(n => n.Status is StatusNF.Autorizada or StatusNF.Cancelada))
            return Conflict(new { mensagem = "A faixa contém nota Autorizada ou Cancelada — essas não podem ser inutilizadas." });

        var config = await configRepo.ObterPorEmpresaAsync(req.EmpresaId, ct)
            ?? throw new InvalidOperationException("Configuração fiscal não encontrada.");
        if (config.CertificadoPfxBase64 is null)
            return BadRequest(new { mensagem = "Certificado digital A1 não configurado." });
        var empresa = await db.Empresas.AsNoTracking().FirstOrDefaultAsync(e => e.Id == req.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        var cUF = (empresa.CodMunicipio ?? "").Length >= 2 ? empresa.CodMunicipio![..2] : "35";
        var tpAmb = config.Ambiente == Domain.Fiscal.Entities.AmbienteFiscal.Producao ? "1" : "2";
        var cnpj = new string((empresa.Cnpj ?? "").Where(char.IsDigit).ToArray());

        // 1. Monta/assina o inutNFe e transmite à SEFAZ.
        var inut = NFeXmlBuilder.GerarInutilizacaoAssinado(
            cnpj, cUF, tpAmb, req.Modelo, req.Serie, req.NumeroInicial, req.NumeroFinal, just, config);
        var resultado = await transmissaoService.InutilizarAsync(inut, config, ct);

        if (!resultado.Autorizada)
            return UnprocessableEntity(new
            {
                mensagem = $"Inutilização não homologada pela SEFAZ: {resultado.MotivoRejeicao}",
                sefaz = resultado.MotivoRejeicao
            });

        // 2. Homologada: marca cada número da faixa como Inutilizada (reaproveita registros
        // rejeitados/em digitação que já existam; cria os que faltarem).
        for (var num = req.NumeroInicial; num <= req.NumeroFinal; num++)
        {
            var nf = notasFaixa.FirstOrDefault(n => n.Numero == num);
            if (nf is null)
            {
                nf = NotaFiscal.Criar(req.EmpresaId, modelo, req.Serie, num, NaturezaOperacao.VendaProduto);
                db.NotasFiscais.Add(nf);
            }
            nf.Inutilizar(just, resultado.Protocolo, resultado.XmlRetorno);
        }
        await db.SaveChangesAsync(ct);

        return Ok(new
        {
            mensagem = $"Faixa {req.NumeroInicial}–{req.NumeroFinal} da série {req.Serie} inutilizada na SEFAZ.",
            protocolo = resultado.Protocolo,
            totalInutilizado = req.NumeroFinal - req.NumeroInicial + 1,
        });
    }

    /// <summary>
    /// Cria NF-e avulsa (não vinculada a venda). Após criada, use POST /{id}/transmitir.
    /// </summary>
    [HttpPost]
    public async Task<IActionResult> Criar([FromBody] CriarNFeRequest req, CancellationToken ct)
    {
        var empresa = await db.Empresas.AsNoTracking()
            .FirstOrDefaultAsync(e => e.Id == req.EmpresaId, ct)
            ?? throw new KeyNotFoundException("Empresa não encontrada.");

        var config = await configRepo.ObterPorEmpresaAsync(req.EmpresaId, ct)
            ?? throw new InvalidOperationException("Configuração fiscal não encontrada para a empresa.");

        var modelo = req.Modelo == 65 ? ModeloNF.NFCe : ModeloNF.NFe;
        var numero = modelo == ModeloNF.NFe
            ? config.AvancarNumeracaoNFe()
            : config.AvancarNumeracaoNFCe();

        string? cpfCnpj = req.Destinatario?.CpfCnpj;
        string? nomeDestinatario = req.Destinatario?.Nome;
        string? emailDestinatario = req.Destinatario?.Email;
        Guid? clienteId = req.ClienteId;

        if (req.ClienteId.HasValue)
        {
            var cliente = await db.Clientes.AsNoTracking()
                .FirstOrDefaultAsync(c => c.Id == req.ClienteId.Value, ct);
            if (cliente is not null)
            {
                cpfCnpj ??= cliente.CpfCnpj;
                nomeDestinatario ??= cliente.Nome;
                emailDestinatario ??= cliente.Email;
            }
        }

        var nota = NotaFiscal.Criar(req.EmpresaId, modelo,
            modelo == ModeloNF.NFe ? config.SerieNFe : config.SerieNFCe,
            numero, NaturezaOperacao.VendaConsumidor, clienteId);

        if (!string.IsNullOrWhiteSpace(cpfCnpj))
            nota.DefinirDestinatario(cpfCnpj, nomeDestinatario ?? "", emailDestinatario);

        int numItem = 1;
        foreach (var itemReq in req.Itens)
        {
            Domain.Estoque.Entities.Produto? produto = null;
            if (itemReq.ProdutoId.HasValue)
                produto = await db.Produtos.AsNoTracking()
                    .FirstOrDefaultAsync(p => p.Id == itemReq.ProdutoId.Value, ct);

            var um = produto is not null
                ? await db.UnidadesMedida.AsNoTracking()
                    .FirstOrDefaultAsync(u => u.Id == produto.UnidadeMedidaId, ct)
                : null;

            var itemNF = ItemNotaFiscal.Criar(
                nota.Id, numItem++,
                produto?.Codigo ?? itemReq.ProdutoId?.ToString()?[..8] ?? numItem.ToString(),
                itemReq.Descricao,
                itemReq.Cfop ?? produto?.Cfop ?? "5102",
                itemReq.Unidade ?? um?.Sigla ?? "UN",
                itemReq.Quantidade,
                itemReq.ValorUnitario,
                itemReq.ValorDesconto,
                ncm: itemReq.Ncm ?? produto?.Ncm,
                cest: itemReq.Cest ?? produto?.Cest,
                produtoId: itemReq.ProdutoId,
                pesavel: um?.Pesavel ?? false);

            if (config.Regime == RegimeTributario.SimplesNacional)
                itemNF.CalcularImpostos(null, itemReq.CsosnIcms ?? produto?.CsosnIcms ?? "400", 0,
                    itemReq.CstPisCofins ?? produto?.CstPisCofins ?? "07", 0, 0);
            else
                itemNF.CalcularImpostos(
                    itemReq.CstIcms ?? produto?.CstIcms ?? "000", null,
                    itemReq.AliqIcms ?? produto?.AliquotaIcms ?? 0,
                    itemReq.CstPisCofins ?? produto?.CstPisCofins ?? "01",
                    itemReq.AliqPis ?? produto?.AliquotaPis ?? 0.65m,
                    itemReq.AliqCofins ?? produto?.AliquotaCofins ?? 3m);

            nota.AdicionarItem(itemNF);
        }

        configRepo.Atualizar(config);
        await repo.AdicionarAsync(nota, ct);
        await uow.SalvarAsync(ct);

        return CreatedAtAction(nameof(Obter), new { id = nota.Id }, new
        {
            nota.Id, nota.Numero, nota.Serie, nota.Modelo,
            Status = nota.Status.ToString(), nota.TotalNota,
            aviso = "Nota em digitação. Use POST /{id}/transmitir para enviar à SEFAZ."
        });
    }
}

// ── DTOs ─────────────────────────────────────────────────────────────────────

public record CriarNFDeVendaRequest(string Modelo = "55");
public record CancelarNFRequest(string Justificativa);

public record InutilizarRequest(
    Guid EmpresaId,
    int Modelo,          // 55 = NF-e, 65 = NFC-e
    int Serie,
    long NumeroInicial,
    long NumeroFinal,
    string Justificativa);

public record CriarNFeRequest(
    Guid EmpresaId,
    int Modelo,                          // 55 = NF-e, 65 = NFC-e
    Guid? ClienteId,
    DestinatarioNFeDto? Destinatario,
    List<ItemNFeDto> Itens,
    string? InformacoesAdicionais = null);

public record DestinatarioNFeDto(
    string? CpfCnpj,
    string? Nome,
    string? Email);

public record ItemNFeDto(
    Guid? ProdutoId,
    string Descricao,
    decimal Quantidade,
    decimal ValorUnitario,
    decimal ValorDesconto = 0,
    string? Cfop = null,
    string? Ncm = null,
    string? Cest = null,
    string? Unidade = null,
    string? CstIcms = null,
    string? CsosnIcms = null,
    decimal? AliqIcms = null,
    string? CstPisCofins = null,
    decimal? AliqPis = null,
    decimal? AliqCofins = null);

public record TransmitirNFeRequest(
    List<PagamentoNFeDto>? Pagamentos = null,
    string? InformacoesAdicionais = null);

public record PagamentoNFeDto(
    string TPag,   // 01=dinheiro, 03=crédito, 04=débito, 17=PIX, etc.
    decimal VPag);
