using Hangfire;
using MediatR;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.Logging;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Infrastructure.Data;
using Sistema.Infrastructure.Jobs;
using Sistema.Domain.Vendas.Entities;
using Sistema.Domain.Vendas.Events;
using System.Security.Cryptography;
using System.Text;

namespace Sistema.Infrastructure.Fiscal;

/// <summary>
/// Ao finalizar a venda: monta e ASSINA o XML da NFC-e e SALVA a nota (status
/// 'Transmitindo'). A TRANSMISSÃO à SEFAZ acontece em SEGUNDO PLANO (Hangfire,
/// <see cref="TransmitirNFCeJob"/>), com retentativa automática — assim uma SEFAZ
/// lenta ou fora NUNCA trava a venda. Todo o processo é protegido: qualquer falha
/// aqui é registrada e NÃO derruba a finalização da venda.
/// </summary>
public class EmitirNFCeHandler(
    SistemaDbContext db,
    IBackgroundJobClient jobs,
    ILogger<EmitirNFCeHandler> logger)
    : INotificationHandler<VendaFinalizadaEvent>
{
    // URLs de consulta QR Code por UF (NT 2013.001 rev. 9 — produção)
    private static readonly Dictionary<string, string> UrlConsultaPorUf = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AC"] = "https://www.sefaznet.ac.gov.br/nfce/consulta",
        ["AL"] = "https://nfce.sefaz.al.gov.br/consultanfce",
        ["AM"] = "https://sistemas.sefaz.am.gov.br/nfceweb/consultaNFCe.html",
        ["AP"] = "https://www.sefaz.ap.gov.br/nfce/nfcep.php",
        ["BA"] = "https://www.sefaz.ba.gov.br/codigobarras/nfce/index.aspx",
        ["CE"] = "https://nfcee.sefaz.ce.gov.br/pages/consultaNFCe.html",
        ["DF"] = "https://www.fazenda.df.gov.br/nfce/consulta",
        ["ES"] = "https://app.sefaz.es.gov.br/ConsultaNFCe",
        ["GO"] = "https://nfce.sefaz.go.gov.br/pages/consultaNFCe.jsf",
        ["MA"] = "https://www.nfce.sefaz.ma.gov.br/portal/consultaNFCe.do",
        ["MG"] = "https://nfce.fazenda.mg.gov.br/portalnfce",
        ["MS"] = "https://www.dfe.ms.gov.br/dfe-portal/faces/pages_sistema/nfce-portal-externo/nfce-consulta-chave-externo.xhtml",
        ["MT"] = "https://www.sefaz.mt.gov.br/nfce/consultanfce",
        ["PA"] = "https://appnfc.sefa.pa.gov.br/portal/view/consultas/nfce/nfceDadosEmitente.seam",
        ["PB"] = "https://www.receita.pb.gov.br/nfce",
        ["PE"] = "https://nfce.sefaz.pe.gov.br/nfce-web/consultarNFCe",
        ["PI"] = "https://www.sefaz.pi.gov.br/nfce/consulta",
        ["PR"] = "https://www.fazenda.pr.gov.br/nfce/consulta",
        ["RJ"] = "https://nfce.fazenda.rj.gov.br/consulta",
        ["RN"] = "https://nfce.set.rn.gov.br/consultarNFCe",
        ["RO"] = "https://www.nfce.sefin.ro.gov.br",
        ["RR"] = "https://www.sefaz.rr.gov.br/nfce/servlet/wp.consulta",
        ["RS"] = "https://www.sefaz.rs.gov.br/NFCE/NFCE-COM.aspx",
        ["SC"] = "https://sat.sef.sc.gov.br/nfce/consulta",
        ["SE"] = "https://nfce.se.gov.br/consultaNFCe",
        ["SP"] = "https://www.nfce.fazenda.sp.gov.br/NFCeConsultaPublica",
        ["TO"] = "https://apps.sefaz.to.gov.br/Portal/portalNFCe",
    };

    private static readonly Dictionary<string, string> UrlHomologacaoPorUf = new(StringComparer.OrdinalIgnoreCase)
    {
        ["AC"] = "https://homologacao.sefaznet.ac.gov.br/nfce/consulta",
        ["AM"] = "https://homnfce.sefaz.am.gov.br/nfceweb/consultaNFCe.html",
        ["BA"] = "https://hnfce.sefaz.ba.gov.br/codigobarras/nfce/index.aspx",
        ["CE"] = "https://hnfcee.sefaz.ce.gov.br/pages/consultaNFCe.html",
        ["GO"] = "https://homolog.sefaz.go.gov.br/nfce/pages/consultaNFCe.jsf",
        ["MG"] = "https://hnfce.fazenda.mg.gov.br/portalnfce",
        ["MS"] = "https://homologacao.dfe.ms.gov.br/dfe-portal/faces/pages_sistema/nfce-portal-externo/nfce-consulta-chave-externo.xhtml",
        ["MT"] = "https://homologacao.sefaz.mt.gov.br/nfce/consultanfce",
        ["PE"] = "https://hom.nfce.sefaz.pe.gov.br/nfce-web/consultarNFCe",
        ["PR"] = "https://homologacao.fazenda.pr.gov.br/nfce/consulta",
        ["RS"] = "https://www.sefaz.rs.gov.br/NFCE/NFCE-COM.aspx",
        ["SC"] = "https://hom.sat.sef.sc.gov.br/nfce/consulta",
        ["SP"] = "https://homologacao.nfce.fazenda.sp.gov.br/NFCeConsultaPublica",
    };

    public async Task Handle(VendaFinalizadaEvent evt, CancellationToken ct)
    {
        // Venda no crediário NÃO gera cupom fiscal (NFC-e) — apenas o cupom
        // simples de venda é impresso pelo caixa.
        if (evt.Pagamentos.Any(p => p.Forma == FormaPagamento.Crediario))
            return;

        // Carregar config fiscal e empresa
        var config = await db.ConfiguracoesFiscais
            .FirstOrDefaultAsync(c => c.EmpresaId == evt.EmpresaId, ct);
        if (config is null) return;

        // Emissão desligada para esta empresa (ex.: filial sem CNPJ válido ainda).
        if (!config.EmissaoNFCeAtiva) return;

        var empresa = await db.Empresas
            .FirstOrDefaultAsync(e => e.Id == evt.EmpresaId, ct);
        if (empresa is null) return;

        // Toda a geração da NFC-e é PROTEGIDA: qualquer falha aqui é registrada e
        // NUNCA derruba a venda (que já foi finalizada e salva antes deste handler).
        try
        {
        // Buscar dados dos produtos para montar itens da NFC-e
        var produtoIds = evt.Itens.Select(i => i.ProdutoId).ToList();
        var produtos = await db.Produtos
            .Where(p => produtoIds.Contains(p.Id))
            .ToDictionaryAsync(p => p.Id, ct);

        // Unidades de medida dos produtos (para sigla e se é pesável — evita
        // arredondar a quantidade de itens por kg para inteiro, zerando o total).
        var unidadeIds = produtos.Values.Select(p => p.UnidadeMedidaId).Distinct().ToList();
        var unidades = await db.UnidadesMedida.AsNoTracking()
            .Where(u => unidadeIds.Contains(u.Id))
            .ToDictionaryAsync(u => u.Id, u => new { u.Sigla, u.Pesavel }, ct);

        // Criar NFC-e
        var numero = config.AvancarNumeracaoNFCe();
        var nfce = NotaFiscal.Criar(
            evt.EmpresaId,
            ModeloNF.NFCe,
            config.SerieNFCe,
            numero,
            NaturezaOperacao.VendaConsumidor,
            clienteId: evt.ClienteId,
            vendaId: evt.VendaId);

        if (!string.IsNullOrWhiteSpace(evt.CpfCnpjConsumidor))
            nfce.DefinirCpfCnpjConsumidor(evt.CpfCnpjConsumidor);

        // Montar itens
        int numItem = 0;
        bool isSimples = empresa.RegimeTributario == "SN";

        foreach (var itemVenda in evt.Itens)
        {
            numItem++;
            produtos.TryGetValue(itemVenda.ProdutoId, out var produto);

            var cfop = empresa.Uf == "SP" ? "5102" : "5102"; // venda dentro do estado

            // Unidade e se é pesável (kg/fracionado) → mantém as casas decimais da qtd.
            var un = produto != null && unidades.TryGetValue(produto.UnidadeMedidaId, out var u) ? u : null;
            var pesavel = (produto?.ProdutoBalanca ?? false) || (produto?.VendidoFracionado ?? false)
                          || (un?.Pesavel ?? false) || (un?.Sigla == "KG");
            var unidadeSigla = string.IsNullOrWhiteSpace(un?.Sigla) ? "UN" : un!.Sigla;

            var item = ItemNotaFiscal.Criar(
                nfce.Id, numItem,
                codigo: produto?.CodigoBarras ?? produto?.Codigo ?? numItem.ToString(),
                descricao: itemVenda.Descricao,
                cfop: cfop,
                unidade: unidadeSigla,
                quantidade: itemVenda.Quantidade,
                valorUnitario: itemVenda.PrecoUnitario,
                valorDesconto: itemVenda.TotalDesconto,
                ncm: produto?.Ncm,
                cest: produto?.Cest,
                produtoId: itemVenda.ProdutoId,
                pesavel: pesavel);

            if (produto is not null)
            {
                item.CalcularImpostos(
                    cstIcms: isSimples ? null : produto.CstIcms,
                    csosnIcms: isSimples ? (produto.CsosnIcms ?? "400") : null,
                    aliqIcms: isSimples ? 0 : produto.AliquotaIcms,
                    cstPis: produto.CstPisCofins ?? "07",
                    aliqPis: produto.AliquotaPis,
                    aliqCofins: produto.AliquotaCofins);
            }

            nfce.AdicionarItem(item);
        }

        // Chave de acesso (44 díg.) calculada UMA vez e reaproveitada no QR e no XML.
        var chave44 = NFeXmlBuilder.CalcularChaveAcesso(nfce, empresa, config);

        // QR Code (NT 2013.001) com a chave real e o CSC da NFC-e
        var uf = empresa.Uf.ToUpper();
        var producao = config.Ambiente == AmbienteFiscal.Producao;
        var ambienteId = producao ? 1 : 2;

        // A SEFAZ valida a URL do QR/consulta (cStat 395 se divergir). SP usa
        // endpoints próprios: /qrcode (URL do QR) e /consulta (urlChave). Demais UFs
        // caem na URL de consulta pública cadastrada.
        string urlQr, urlChave;
        if (uf == "SP")
        {
            var host = producao
                ? "https://www.nfce.fazenda.sp.gov.br"
                : "https://www.homologacao.nfce.fazenda.sp.gov.br";
            urlQr    = $"{host}/qrcode";
            urlChave = $"{host}/consulta";
        }
        else
        {
            urlChave = (producao ? UrlConsultaPorUf : UrlHomologacaoPorUf)
                .GetValueOrDefault(uf, UrlConsultaPorUf["SP"]);
            urlQr = urlChave;
        }

        var qrCodeData = GerarQrCodeData(chave44, ambienteId, config.CscIdNFCe, config.CscTokenNFCe);
        // No XML da NFC-e: <qrCode> é a URL COMPLETA (base?p=params) e <urlChave> é
        // apenas a URL base de consulta (máx. 85 caracteres).
        nfce.RegistrarQrCode($"{urlQr}?p={qrCodeData}", urlChave);

        // Monta e ASSINA o XML (local e rápido). NÃO transmite aqui — a transmissão
        // à SEFAZ é feita em segundo plano pelo TransmitirNFCeJob (com retentativa),
        // para que uma SEFAZ lenta ou fora nunca trave a finalização da venda.
        try
        {
            var pagamentos = evt.Pagamentos
                .Select(p => (TPag: MapearTPag(p.Forma), VPag: p.Valor))
                .ToList();

            // BLINDAGEM FISCAL: a TAXA DE ENTREGA (não fiscal) pode estar embutida no
            // pagamento (ex.: entrega paga em dinheiro/Pix = produtos + taxa). O vPag da
            // NFC-e deve somar o total da NOTA (produtos), senão a SEFAZ rejeita
            // (vPag ≠ vNF). Reduz o excedente do maior pagamento.
            var somaPag = pagamentos.Sum(p => p.VPag);
            if (somaPag > evt.Total + 0.01m && pagamentos.Count > 0)
            {
                var excedente = somaPag - evt.Total;
                var idx = pagamentos
                    .Select((p, i) => (p.VPag, i))
                    .OrderByDescending(x => x.VPag).First().i;
                pagamentos[idx] = (pagamentos[idx].TPag, Math.Max(0m, pagamentos[idx].VPag - excedente));
                pagamentos = pagamentos.Where(p => p.VPag > 0m).ToList();
            }
            // Centavos de arredondamento: a nota não pode passar do que foi cobrado (cStat 865).
            nfce.AjustarCentavosAoPago(Math.Min(evt.Total, pagamentos.Sum(p => p.VPag)));

            var xmlAssinado = NFeXmlBuilder.GerarXmlAssinadoComChave(nfce, empresa, config, chave44, pagamentos);
            nfce.RegistrarTransmissao(chave44, xmlAssinado);   // status Transmitindo + guarda o XML assinado
        }
        catch (Exception ex)
        {
            // Sem certificado / erro ao montar o XML: nota fica rejeitada para correção (venda segue).
            nfce.RegistrarRejeicao($"Falha ao gerar XML: {ex.Message}", "");
        }

        db.NotasFiscais.Add(nfce);

        // Vincular nota fiscal à venda
        var venda = await db.Vendas.FirstOrDefaultAsync(v => v.Id == evt.VendaId, ct);
        venda?.VincularNotaFiscal(nfce.Id);

        await db.SaveChangesAsync(ct);

        // Enfileira a transmissão à SEFAZ em segundo plano (só se o XML foi gerado).
        if (nfce.Status == StatusNF.Transmitindo)
            jobs.Enqueue<TransmitirNFCeJob>(j => j.ExecutarAsync(nfce.Id));
        }
        catch (Exception ex)
        {
            // Blindagem final: emissão de NFC-e jamais derruba a venda.
            logger.LogError(ex, "[NFCe] Falha ao gerar a NFC-e da venda {Venda} — venda mantida.", evt.VendaId);
        }
    }

    /// <summary>Forma de pagamento interna → tPag da SEFAZ (Anexo I do MOC).</summary>
    private static string MapearTPag(FormaPagamento forma) => forma switch
    {
        FormaPagamento.Dinheiro      => "01",
        FormaPagamento.Cheque        => "02",
        FormaPagamento.CartaoCredito => "03",
        FormaPagamento.CartaoDebito  => "04",
        FormaPagamento.Crediario     => "05",  // crédito loja
        FormaPagamento.Vale          => "10",  // vale alimentação/refeição (aprox.)
        FormaPagamento.Boleto        => "15",  // boleto bancário
        FormaPagamento.Pix           => "17",  // pagamento instantâneo (Pix)
        _                            => "99",  // outros
    };

    // A chave de acesso é calculada por NFeXmlBuilder.CalcularChaveAcesso (única fonte).

    // Monta o parâmetro p= do QR Code conforme NT 2013.001
    // Formato: chave|versao|ambiente|csc_id|digest_sha1_hex
    private static string GerarQrCodeData(string chave, int ambiente, string? cscId, string? cscToken)
    {
        var versao = "2";
        var idCsc = cscId ?? "000001";
        var token = cscToken ?? string.Empty;

        // Hash SHA-1 de (chave + "|" + versao + "|" + ambiente + "|" + idCsc + token)
        var payload = $"{chave}|{versao}|{ambiente}|{idCsc}{token}";
        var hash = Convert.ToHexString(SHA1.HashData(Encoding.UTF8.GetBytes(payload))).ToUpper();

        return $"{chave}|{versao}|{ambiente}|{idCsc}|{hash}";
    }
}
