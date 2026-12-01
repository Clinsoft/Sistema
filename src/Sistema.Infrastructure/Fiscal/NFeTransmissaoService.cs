using Microsoft.Extensions.Logging;
using Sistema.Domain.Fiscal.Entities;
using Sistema.Domain.Fiscal.Interfaces;
using System.Net.Http.Headers;
using System.Security.Cryptography.X509Certificates;
using System.Text;
using System.Xml;

namespace Sistema.Infrastructure.Fiscal;

/// <summary>
/// Transmite NF-e/NFC-e assinada para o webservice de autorização da SEFAZ
/// usando SOAP 1.2 com TLS mútuo (certificado A1).
/// </summary>
public class NFeTransmissaoService(ILogger<NFeTransmissaoService> logger) : INFeTransmissaoService
{
    // ── URLs ──────────────────────────────────────────────────────────────────
    // NF-e (mod 55) SP
    private const string UrlNFeProducao    = "https://nfe.fazenda.sp.gov.br/ws/nfeautorizacao4.asmx";
    private const string UrlNFeHomologacao = "https://homologacao.nfe.fazenda.sp.gov.br/ws/nfeautorizacao4.asmx";
    // NFC-e (mod 65) SP — usa o MESMO serviço NFeAutorizacao4 da NF-e, só muda o host.
    // (Não existe serviço "NFCeAutorizacao4" na SEFAZ — usar esse nome retorna HTTP 404.)
    private const string UrlNFCeProducao    = "https://nfce.fazenda.sp.gov.br/ws/NFeAutorizacao4.asmx";
    private const string UrlNFCeHomologacao = "https://homologacao.nfce.fazenda.sp.gov.br/ws/NFeAutorizacao4.asmx";

    // ── SOAP action ───────────────────────────────────────────────────────────
    // O serviço de autorização é sempre NFeAutorizacao4 (NF-e e NFC-e).
    private const string ActionNFe  = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeAutorizacao4/nfeAutorizacaoLote";
    private const string ActionNFCe = ActionNFe;

    // ── Recepção de eventos (cancelamento 110111) ──────────────────────────────
    private const string UrlEventoNFeProducao     = "https://nfe.fazenda.sp.gov.br/ws/nferecepcaoevento4.asmx";
    private const string UrlEventoNFeHomologacao  = "https://homologacao.nfe.fazenda.sp.gov.br/ws/nferecepcaoevento4.asmx";
    private const string UrlEventoNFCeProducao    = "https://nfce.fazenda.sp.gov.br/ws/NFeRecepcaoEvento4.asmx";
    private const string UrlEventoNFCeHomologacao = "https://homologacao.nfce.fazenda.sp.gov.br/ws/NFeRecepcaoEvento4.asmx";
    private const string ActionEvento = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeRecepcaoEvento4/nfeRecepcaoEvento";
    private const string WsdlNsEvento = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeRecepcaoEvento4";

    // ── Inutilização de numeração (NFeInutilizacao4) SP ─────────────────────────
    private const string UrlInutProducao    = "https://nfe.fazenda.sp.gov.br/ws/nfeinutilizacao4.asmx";
    private const string UrlInutHomologacao = "https://homologacao.nfe.fazenda.sp.gov.br/ws/nfeinutilizacao4.asmx";
    // NFC-e (mod 65) tem host PRÓPRIO também na inutilização (o de NF-e não responde p/ mod 65 → timeout).
    private const string UrlInutNFCeProducao    = "https://nfce.fazenda.sp.gov.br/ws/NFeInutilizacao4.asmx";
    private const string UrlInutNFCeHomologacao = "https://homologacao.nfce.fazenda.sp.gov.br/ws/NFeInutilizacao4.asmx";
    private const string ActionInut = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeInutilizacao4/nfeInutilizacaoNF";
    private const string WsdlNsInut = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeInutilizacao4";

    public async Task<ResultadoTransmissao> TransmitirAsync(
        string xmlAssinado,
        ConfiguracaoFiscal config,
        CancellationToken ct = default)
    {
        // Detectar modelo a partir do conteúdo XML (mod 55 ou 65)
        var isNFCe = xmlAssinado.Contains("<mod>65</mod>");
        var url = (isNFCe, config.Ambiente) switch
        {
            (true,  AmbienteFiscal.Producao)    => UrlNFCeProducao,
            (true,  _)                           => UrlNFCeHomologacao,
            (false, AmbienteFiscal.Producao)    => UrlNFeProducao,
            (false, _)                           => UrlNFeHomologacao
        };
        var action = isNFCe ? ActionNFCe : ActionNFe;
        // Namespace do serviço é sempre NFeAutorizacao4 (vale para NF-e e NFC-e).
        var wsdlNs = "http://www.portalfiscal.inf.br/nfe/wsdl/NFeAutorizacao4";
        var tpAmb = config.Ambiente == AmbienteFiscal.Producao ? "1" : "2";

        try
        {
            var cert = CarregarCertificado(config);
            if (cert is null)
                return new ResultadoTransmissao(false, null, "Certificado digital não configurado.", null);

            var idLote = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            var envelope = MontarEnvelopeSOAP(xmlAssinado, wsdlNs, idLote, tpAmb);

            logger.LogInformation("Transmitindo NF-e para SEFAZ: {Url}", url);
            var responseXml = await EnviarSOAPAsync(url, action, envelope, cert, ct);
            logger.LogInformation("Resposta SEFAZ: {Response}",
                responseXml[..Math.Min(600, responseXml.Length)]);

            return ParsearResposta(responseXml);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao transmitir NF-e para SEFAZ");
            return new ResultadoTransmissao(false, null, $"Erro de comunicação: {ex.Message}", null);
        }
    }

    public async Task<ResultadoTransmissao> CancelarAsync(
        string eventoXmlAssinado,
        ConfiguracaoFiscal config,
        bool isNFCe,
        CancellationToken ct = default)
    {
        var url = (isNFCe, config.Ambiente) switch
        {
            (true,  AmbienteFiscal.Producao) => UrlEventoNFCeProducao,
            (true,  _)                        => UrlEventoNFCeHomologacao,
            (false, AmbienteFiscal.Producao) => UrlEventoNFeProducao,
            (false, _)                        => UrlEventoNFeHomologacao
        };
        try
        {
            var cert = CarregarCertificado(config);
            if (cert is null)
                return new ResultadoTransmissao(false, null, "Certificado digital não configurado.", null);

            var idLote = DateTimeOffset.UtcNow.ToUnixTimeMilliseconds().ToString();
            // cUF do próprio evento (cOrgao).
            var cUF = "35";
            var mCUF = System.Text.RegularExpressions.Regex.Match(eventoXmlAssinado, @"<cOrgao>(\d+)</cOrgao>");
            if (mCUF.Success) cUF = mCUF.Groups[1].Value;

            var envEvento = $"<envEvento versao=\"1.00\" xmlns=\"http://www.portalfiscal.inf.br/nfe\">"
                          + $"<idLote>{idLote}</idLote>{eventoXmlAssinado}</envEvento>";

            var envelope = $"""
                <?xml version="1.0" encoding="utf-8"?>
                <soap12:Envelope xmlns:soap12="http://www.w3.org/2003/05/soap-envelope">
                  <soap12:Header>
                    <nfeCabecMsg xmlns="{WsdlNsEvento}">
                      <cUF>{cUF}</cUF>
                      <versaoDados>1.00</versaoDados>
                    </nfeCabecMsg>
                  </soap12:Header>
                  <soap12:Body>
                    <nfeDadosMsg xmlns="{WsdlNsEvento}">{envEvento}</nfeDadosMsg>
                  </soap12:Body>
                </soap12:Envelope>
                """;
            envelope = System.Text.RegularExpressions.Regex.Replace(envelope, @">\s+<", "><").Trim();

            logger.LogInformation("Transmitindo evento de cancelamento para SEFAZ: {Url}", url);
            var responseXml = await EnviarSOAPAsync(url, ActionEvento, envelope, cert, ct);
            logger.LogInformation("Resposta cancelamento SEFAZ: {Response}",
                responseXml[..Math.Min(600, responseXml.Length)]);

            return ParsearRespostaEvento(responseXml);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao cancelar NF-e/NFC-e na SEFAZ");
            return new ResultadoTransmissao(false, null, $"Erro de comunicação: {ex.Message}", null);
        }
    }

    public async Task<ResultadoTransmissao> InutilizarAsync(
        string inutXmlAssinado, ConfiguracaoFiscal config, CancellationToken ct = default)
    {
        var isNFCe = inutXmlAssinado.Contains("<mod>65</mod>");
        var url = (isNFCe, config.Ambiente) switch
        {
            (true,  AmbienteFiscal.Producao) => UrlInutNFCeProducao,
            (true,  _)                        => UrlInutNFCeHomologacao,
            (false, AmbienteFiscal.Producao) => UrlInutProducao,
            (false, _)                        => UrlInutHomologacao
        };
        try
        {
            var cert = CarregarCertificado(config);
            if (cert is null)
                return new ResultadoTransmissao(false, null, "Certificado digital não configurado.", null);

            var cUF = "35";
            var mCUF = System.Text.RegularExpressions.Regex.Match(inutXmlAssinado, @"<cUF>(\d+)</cUF>");
            if (mCUF.Success) cUF = mCUF.Groups[1].Value;

            var envelope = $"""
                <?xml version="1.0" encoding="utf-8"?>
                <soap12:Envelope xmlns:soap12="http://www.w3.org/2003/05/soap-envelope">
                  <soap12:Header>
                    <nfeCabecMsg xmlns="{WsdlNsInut}">
                      <cUF>{cUF}</cUF>
                      <versaoDados>4.00</versaoDados>
                    </nfeCabecMsg>
                  </soap12:Header>
                  <soap12:Body>
                    <nfeDadosMsg xmlns="{WsdlNsInut}">{inutXmlAssinado}</nfeDadosMsg>
                  </soap12:Body>
                </soap12:Envelope>
                """;
            envelope = System.Text.RegularExpressions.Regex.Replace(envelope, @">\s+<", "><").Trim();

            logger.LogInformation("Transmitindo inutilização para SEFAZ: {Url}", url);
            var responseXml = await EnviarSOAPAsync(url, ActionInut, envelope, cert, ct);
            logger.LogInformation("Resposta inutilização SEFAZ: {Response}",
                responseXml[..Math.Min(2000, responseXml.Length)]);   // inteiro: traz o nProt

            return ParsearRespostaInutilizacao(responseXml);
        }
        catch (Exception ex)
        {
            logger.LogError(ex, "Erro ao inutilizar numeração na SEFAZ");
            return new ResultadoTransmissao(false, null, $"Erro de comunicação: {ex.Message}", null);
        }
    }

    private static ResultadoTransmissao ParsearRespostaInutilizacao(string xml)
    {
        try
        {
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("nfe", "http://www.portalfiscal.inf.br/nfe");

            var fault = doc.SelectSingleNode("//*[local-name()='Fault']");
            if (fault != null)
            {
                var m = fault.SelectSingleNode("*[local-name()='Text']")?.InnerText ?? "Erro SOAP SEFAZ";
                return new ResultadoTransmissao(false, null, m, xml);
            }

            var inf = doc.SelectSingleNode("//nfe:retInutNFe/nfe:infInut", ns);
            var cStat = inf?.SelectSingleNode("nfe:cStat", ns)?.InnerText
                     ?? doc.SelectSingleNode("//nfe:cStat", ns)?.InnerText ?? "";
            var xMot  = inf?.SelectSingleNode("nfe:xMotivo", ns)?.InnerText
                     ?? doc.SelectSingleNode("//nfe:xMotivo", ns)?.InnerText ?? "";
            var nProt = inf?.SelectSingleNode("nfe:nProt", ns)?.InnerText;

            // 102 = Inutilização de número homologada.
            var ok = cStat == "102";
            return ok
                ? new ResultadoTransmissao(true, nProt, null, xml)
                : new ResultadoTransmissao(false, null, $"SEFAZ {cStat}: {xMot}", xml);
        }
        catch (Exception ex)
        {
            return new ResultadoTransmissao(false, null, $"Erro ao parsear resposta: {ex.Message}", xml);
        }
    }

    private static ResultadoTransmissao ParsearRespostaEvento(string xml)
    {
        try
        {
            var doc = new XmlDocument();
            doc.LoadXml(xml);
            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("nfe", "http://www.portalfiscal.inf.br/nfe");

            var fault = doc.SelectSingleNode("//*[local-name()='Fault']");
            if (fault != null)
            {
                var m = fault.SelectSingleNode("*[local-name()='Text']")?.InnerText ?? "Erro SOAP SEFAZ";
                return new ResultadoTransmissao(false, null, m, xml);
            }

            // O resultado do evento está em retEvento/infEvento.
            var inf = doc.SelectSingleNode("//nfe:retEvento/nfe:infEvento", ns);
            var cStat = inf?.SelectSingleNode("nfe:cStat", ns)?.InnerText
                     ?? doc.SelectSingleNode("//nfe:cStat", ns)?.InnerText ?? "";
            var xMot  = inf?.SelectSingleNode("nfe:xMotivo", ns)?.InnerText
                     ?? doc.SelectSingleNode("//nfe:xMotivo", ns)?.InnerText ?? "";
            var nProt = inf?.SelectSingleNode("nfe:nProt", ns)?.InnerText;

            // 135 = evento registrado e vinculado; 155 = registrado fora do prazo.
            var ok = cStat is "135" or "155";
            return ok
                ? new ResultadoTransmissao(true, nProt, null, xml)
                : new ResultadoTransmissao(false, null, $"SEFAZ {cStat}: {xMot}", xml);
        }
        catch (Exception ex)
        {
            return new ResultadoTransmissao(false, null, $"Erro ao parsear resposta: {ex.Message}", xml);
        }
    }

    // ── Montagem do envelope SOAP 1.2 ─────────────────────────────────────────

    private static string MontarEnvelopeSOAP(string xmlNFe, string wsdlNs, string idLote, string tpAmb)
    {
        // Remove o prólogo <?xml ...?> — ele NÃO pode ir embutido no meio do
        // envelope SOAP (senão o documento fica malformado e a SEFAZ devolve HTTP 400).
        xmlNFe = System.Text.RegularExpressions.Regex.Replace(
            xmlNFe, @"^\s*<\?xml[^>]*\?>\s*", "", System.Text.RegularExpressions.RegexOptions.Singleline);

        // Extrair o cUF do XML (usado no cabeçalho)
        var cUF = "35"; // SP padrão; extrai do XML se presente
        var mCUF = System.Text.RegularExpressions.Regex.Match(xmlNFe, @"<cUF>(\d+)</cUF>");
        if (mCUF.Success) cUF = mCUF.Groups[1].Value;

        var env = $"""
            <?xml version="1.0" encoding="utf-8"?>
            <soap12:Envelope xmlns:soap12="http://www.w3.org/2003/05/soap-envelope">
              <soap12:Header>
                <nfeCabecMsg xmlns="{wsdlNs}">
                  <cUF>{cUF}</cUF>
                  <versaoDados>4.00</versaoDados>
                </nfeCabecMsg>
              </soap12:Header>
              <soap12:Body>
                <nfeDadosMsg xmlns="{wsdlNs}">
                  <enviNFe versao="4.00" xmlns="http://www.portalfiscal.inf.br/nfe">
                    <idLote>{idLote}</idLote>
                    <indSinc>1</indSinc>
                    {xmlNFe}
                  </enviNFe>
                </nfeDadosMsg>
              </soap12:Body>
            </soap12:Envelope>
            """;

        // A SEFAZ recusa (cStat 588) qualquer caractere de edição (quebra de linha,
        // tab, espaço) ENTRE as tags. Remove os espaços entre tags e apara as pontas.
        // Não afeta o conteúdo de texto (só casa ">" seguido de espaços e depois "<")
        // nem a assinatura (o infNFe já é escrito sem espaços entre tags).
        return System.Text.RegularExpressions.Regex.Replace(env, @">\s+<", "><").Trim();
    }

    // ── Envio HTTP ────────────────────────────────────────────────────────────

    private static async Task<string> EnviarSOAPAsync(
        string url, string action, string envelope,
        X509Certificate2 cert, CancellationToken ct)
    {
        var handler = new SocketsHttpHandler
        {
            SslOptions = new System.Net.Security.SslClientAuthenticationOptions
            {
                ClientCertificates = new X509CertificateCollection { cert },
                RemoteCertificateValidationCallback = (_, _, _, _) => true,
                EnabledSslProtocols =
                    System.Security.Authentication.SslProtocols.Tls12 |
                    System.Security.Authentication.SslProtocols.Tls13
            }
        };

        using var client = new HttpClient(handler) { Timeout = TimeSpan.FromSeconds(30) };

        var bytes   = Encoding.UTF8.GetBytes(envelope);
        var content = new ByteArrayContent(bytes);
        content.Headers.ContentType =
            MediaTypeHeaderValue.Parse($"application/soap+xml;charset=utf-8;action=\"{action}\"");

        var response = await client.PostAsync(url, content, ct);
        var body     = await response.Content.ReadAsStringAsync(ct);

        if (!response.IsSuccessStatusCode)
            throw new HttpRequestException($"SEFAZ HTTP {(int)response.StatusCode}: {body[..Math.Min(800, body.Length)]}");

        return body;
    }

    // ── Parse da resposta ────────────────────────────────────────────────────

    private static ResultadoTransmissao ParsearResposta(string xml)
    {
        try
        {
            var doc = new XmlDocument();
            doc.LoadXml(xml);

            var ns = new XmlNamespaceManager(doc.NameTable);
            ns.AddNamespace("nfe",    "http://www.portalfiscal.inf.br/nfe");
            ns.AddNamespace("soap12", "http://www.w3.org/2003/05/soap-envelope");

            // Verifica SOAP Fault
            var fault = doc.SelectSingleNode("//*[local-name()='Fault']");
            if (fault != null)
            {
                var msg = fault.SelectSingleNode("*[local-name()='Text']")?.InnerText
                       ?? fault.SelectSingleNode("faultstring")?.InnerText
                       ?? "Erro SOAP SEFAZ";
                return new ResultadoTransmissao(false, null, msg, xml);
            }

            // O resultado REAL da nota está em protNFe/infProt. O cStat do nível do
            // lote (retEnviNFe) costuma ser 104 "Lote processado" — que não diz se a
            // nota foi autorizada ou rejeitada. Então priorizamos o protNFe; só caímos
            // para o cStat do lote quando não há protNFe (ex.: lote rejeitado no schema).
            var infProt = doc.SelectSingleNode("//nfe:protNFe/nfe:infProt", ns);
            var cStat  = infProt?.SelectSingleNode("nfe:cStat",  ns)?.InnerText
                      ?? doc.SelectSingleNode("//nfe:cStat",  ns)?.InnerText ?? "";
            var xMot   = infProt?.SelectSingleNode("nfe:xMotivo", ns)?.InnerText
                      ?? doc.SelectSingleNode("//nfe:xMotivo",ns)?.InnerText ?? "";
            var nProt  = infProt?.SelectSingleNode("nfe:nProt",  ns)?.InnerText
                      ?? doc.SelectSingleNode("//nfe:nProt",  ns)?.InnerText;

            // cStat 100=autorizada, 150=autorizada fora do prazo, 204=duplicata (já autorizada)
            var autorizada = cStat is "100" or "150" or "204";

            return autorizada
                ? new ResultadoTransmissao(true, nProt, null, xml)
                : new ResultadoTransmissao(false, null, $"SEFAZ {cStat}: {xMot}", xml);
        }
        catch (Exception ex)
        {
            return new ResultadoTransmissao(false, null, $"Erro ao parsear resposta: {ex.Message}", xml);
        }
    }

    // ── Carregar certificado A1 ───────────────────────────────────────────────

    private static X509Certificate2? CarregarCertificado(ConfiguracaoFiscal config)
    {
        if (config.CertificadoPfxBase64 is null) return null;

        var bytes = Convert.FromBase64String(config.CertificadoPfxBase64);
        // No Linux/OpenSSL 3, EphemeralKeySet + TLS de cliente causa SIGSEGV (use-after-free)
        // logo após a chamada ao SEFAZ. PersistKeySet mantém a chave estável e evita o crash.
        var flags = System.Runtime.InteropServices.RuntimeInformation.IsOSPlatform(
                        System.Runtime.InteropServices.OSPlatform.Linux)
            ? X509KeyStorageFlags.Exportable | X509KeyStorageFlags.PersistKeySet
            : X509KeyStorageFlags.Exportable | X509KeyStorageFlags.MachineKeySet;

        return new X509Certificate2(bytes, config.CertificadoSenha, flags);
    }
}
