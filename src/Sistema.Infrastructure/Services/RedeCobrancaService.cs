using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Sistema.Infrastructure.Services;

/// <summary>
/// Integração com a Rede/Itaú para cobrança ONLINE:
///   • Pix (e.Rede): QR/copia-e-cola via POST /v2/transactions kind=Pix.
///   • Link de Pagamento: página hospedada (cartão de crédito + Pix) via /payment-link/v1.
/// Autenticação OAuth 2.0 (client_credentials → Bearer, cache ~24 min). Credenciais e
/// ambiente lidos da configuração do servidor (nunca no código). Chaves:
///   Rede:Ambiente = "sandbox" | "producao"
///   Rede:ClientId / Rede:ClientSecret            (e.Rede / Pix)
///   Rede:Link:ClientId / Rede:Link:ClientSecret  (Link de Pagamento)
///   Rede:Link:CompanyNumber                      (PV do estabelecimento, header do Link)
///   (opcionais p/ sobrescrever URLs) Rede:TokenUrl, Rede:TransactionsUrl,
///   Rede:Link:TokenUrl, Rede:Link:BaseUrl
/// </summary>
public class RedeCobrancaService(HttpClient http, IConfiguration config)
{
    public bool EhSandbox =>
        !string.Equals(config["Rede:Ambiente"], "producao", StringComparison.OrdinalIgnoreCase);

    // ── Pix (e.Rede) ──────────────────────────────────────────────────────────
    public bool Configurado =>
        !string.IsNullOrWhiteSpace(config["Rede:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["Rede:ClientSecret"]);

    private string PixTokenUrl => config["Rede:TokenUrl"]
        ?? (EhSandbox ? "https://rl7-sandbox-api.useredecloud.com.br/oauth2/token"
                      : "https://api.userede.com.br/redelabs/oauth2/token");
    private string TransactionsUrl => config["Rede:TransactionsUrl"]
        ?? (EhSandbox ? "https://sandbox-erede.useredecloud.com.br/v2/transactions"
                      : "https://api.userede.com.br/erede/v2/transactions");

    // ── Link de Pagamento ─────────────────────────────────────────────────────
    public bool LinkConfigurado =>
        !string.IsNullOrWhiteSpace(config["Rede:Link:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["Rede:Link:ClientSecret"]) &&
        !string.IsNullOrWhiteSpace(config["Rede:Link:CompanyNumber"]);

    private string LinkTokenUrl => config["Rede:Link:TokenUrl"]
        ?? (EhSandbox ? "https://rl7-sandbox-api.useredecloud.com.br/oauth2/token"
                      : "https://api.userede.com.br/redelabs/oauth2/token");
    private string LinkBaseUrl => (config["Rede:Link:BaseUrl"]
        ?? (EhSandbox ? "https://payments-apisandbox.useredecloud.com.br/payment-link"
                      : "https://payments-api.useredecloud.com.br/payment-link")).TrimEnd('/');

    private static readonly Dictionary<string, (string Token, DateTime Exp)> _tokenCache = new();
    private static readonly SemaphoreSlim _tokenLock = new(1, 1);

    // ── PIX ───────────────────────────────────────────────────────────────────
    public record PixCriado(string Tid, string CopiaCola, string? QrCodeImageBase64,
        string ReturnCode, string ReturnMessage);

    /// <summary>Gera uma cobrança Pix (QR Code) na e.Rede.</summary>
    public async Task<PixCriado> CriarPixAsync(string reference, long valorCentavos,
        DateTime expiraEm, CancellationToken ct = default)
    {
        if (!Configurado) throw NaoConfig("Rede:ClientId/ClientSecret");
        if (valorCentavos <= 0) throw new ArgumentException("Valor inválido.", nameof(valorCentavos));

        var token = await ObterTokenAsync(config["Rede:ClientId"]!, config["Rede:ClientSecret"]!, PixTokenUrl, "pix", ct);
        var payload = new
        {
            kind = "Pix",
            reference,
            amount = valorCentavos,
            qrCode = new { dateTimeExpiration = expiraEm.ToString("yyyy-MM-ddTHH:mm:ss") },
        };
        using var doc = await EnviarAsync(HttpMethod.Post, TransactionsUrl, token, payload, null, ct);
        var root = doc.RootElement;
        var tid = Txt(root, "tid") ?? "";
        string? copiaCola = null, imagem = null;
        if (root.TryGetProperty("qrCodeResponse", out var qr) && qr.ValueKind == JsonValueKind.Object)
        {
            copiaCola = Txt(qr, "qrCodeData");
            imagem = Txt(qr, "qrCodeImage");
        }
        if (string.IsNullOrEmpty(copiaCola))
            throw new InvalidOperationException(
                $"Rede não retornou o QR Pix (returnCode {Txt(root, "returnCode")}: {Txt(root, "returnMessage")}).");
        return new PixCriado(tid, copiaCola, imagem, Txt(root, "returnCode") ?? "", Txt(root, "returnMessage") ?? "");
    }

    public record StatusCobranca(string Status, bool Pago);

    /// <summary>Consulta o status de uma transação Pix pelo TID (Approved = pago).</summary>
    public async Task<StatusCobranca> ConsultarPixAsync(string tid, CancellationToken ct = default)
    {
        var token = await ObterTokenAsync(config["Rede:ClientId"]!, config["Rede:ClientSecret"]!, PixTokenUrl, "pix", ct);
        using var doc = await EnviarAsync(HttpMethod.Get, $"{TransactionsUrl}/{tid}", token, null, null, ct);
        var root = doc.RootElement;
        var status = Txt(root, "status");
        if (status is null && root.TryGetProperty("authorization", out var a) && a.ValueKind == JsonValueKind.Object)
            status = Txt(a, "status");
        status ??= "Pending";
        return new StatusCobranca(status, string.Equals(status, "Approved", StringComparison.OrdinalIgnoreCase));
    }

    // ── LINK DE PAGAMENTO (cartão + Pix) ──────────────────────────────────────
    public record LinkCriado(string PaymentLinkId, string Url);

    /// <summary>Cria um Link de Pagamento hospedado (cartão de crédito + Pix).</summary>
    /// <param name="valorReais">Valor em reais (ex.: 100.00).</param>
    /// <param name="expiraEm">Expiração (máx. 15 dias à frente).</param>
    public async Task<LinkCriado> CriarLinkAsync(string reference, decimal valorReais, DateTime expiraEm,
        string descricao, CancellationToken ct = default)
    {
        if (!LinkConfigurado) throw NaoConfig("Rede:Link:ClientId/ClientSecret/CompanyNumber");
        if (valorReais <= 0) throw new ArgumentException("Valor inválido.", nameof(valorReais));

        var token = await ObterTokenAsync(config["Rede:Link:ClientId"]!, config["Rede:Link:ClientSecret"]!, LinkTokenUrl, "link", ct);
        var payload = new
        {
            amount = Math.Round(valorReais, 2),
            expirationDate = expiraEm.ToString("MM/dd/yyyy"),          // formato da Rede: MM/DD/YYYY
            installments = 1,
            paymentOptions = new[] { "credit", "pix" },
            description = descricao.Length > 50 ? descricao[..50] : descricao,
            comments = reference,
        };
        var headers = new Dictionary<string, string> { ["Company-number"] = config["Rede:Link:CompanyNumber"]! };
        using var doc = await EnviarAsync(HttpMethod.Post, $"{LinkBaseUrl}/v1/create", token, payload, headers, ct);
        var root = doc.RootElement;
        var id = Txt(root, "paymentLinkId");
        var url = Txt(root, "url");
        if (string.IsNullOrEmpty(id) || string.IsNullOrEmpty(url))
            throw new InvalidOperationException($"Rede não retornou o link ({Txt(root, "message")}).");
        return new LinkCriado(id, url);
    }

    /// <summary>Consulta um Link de Pagamento (status PAID = pago).</summary>
    public async Task<StatusCobranca> ConsultarLinkAsync(string paymentLinkId, CancellationToken ct = default)
    {
        var token = await ObterTokenAsync(config["Rede:Link:ClientId"]!, config["Rede:Link:ClientSecret"]!, LinkTokenUrl, "link", ct);
        var headers = new Dictionary<string, string> { ["Company-number"] = config["Rede:Link:CompanyNumber"]! };
        using var doc = await EnviarAsync(HttpMethod.Get, $"{LinkBaseUrl}/v1/details/{paymentLinkId}", token, null, headers, ct);
        var root = doc.RootElement;
        var status = root.TryGetProperty("Order", out var o) && o.ValueKind == JsonValueKind.Object
            ? Txt(o, "status") : Txt(root, "status");
        status ??= "CREATED";
        return new StatusCobranca(status, string.Equals(status, "PAID", StringComparison.OrdinalIgnoreCase));
    }

    // ── infraestrutura ────────────────────────────────────────────────────────
    private static InvalidOperationException NaoConfig(string chaves) =>
        new($"Integração Rede não configurada. Defina {chaves} no servidor.");

    private async Task<JsonDocument> EnviarAsync(HttpMethod metodo, string url, string token,
        object? payload, Dictionary<string, string>? headers, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(metodo, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (headers is not null) foreach (var h in headers) req.Headers.TryAddWithoutValidation(h.Key, h.Value);
        if (payload is not null)
        {
            var content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");
            // O simulador (WireMock) da Rede só casa com Content-Type EXATO "application/json"
            // — com "; charset=utf-8" dá 404 "Request was not matched". Remove o charset.
            content.Headers.ContentType!.CharSet = null;
            req.Content = content;
        }

        using var resp = await http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Erro da Rede ({(int)resp.StatusCode}): {Resumir(body)}");
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
    }

    private async Task<string> ObterTokenAsync(string clientId, string clientSecret, string tokenUrl, string escopo, CancellationToken ct)
    {
        var key = $"{escopo}:{clientId}";
        lock (_tokenCache)
            if (_tokenCache.TryGetValue(key, out var c) && c.Exp > DateTime.UtcNow) return c.Token;

        await _tokenLock.WaitAsync(ct);
        try
        {
            lock (_tokenCache)
                if (_tokenCache.TryGetValue(key, out var c) && c.Exp > DateTime.UtcNow) return c.Token;

            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
            using var req = new HttpRequestMessage(HttpMethod.Post, tokenUrl)
            {
                Content = new FormUrlEncodedContent(new[] { new KeyValuePair<string, string>("grant_type", "client_credentials") }),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

            using var resp = await http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException($"Falha ao autenticar na Rede ({(int)resp.StatusCode}): {Resumir(body)}");

            using var doc = JsonDocument.Parse(body);
            var token = doc.RootElement.GetProperty("access_token").GetString()!;
            var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 1440;
            var exp = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 180));
            lock (_tokenCache) { _tokenCache[key] = (token, exp); }
            return token;
        }
        finally { _tokenLock.Release(); }
    }

    private static string? Txt(JsonElement el, string prop) =>
        el.TryGetProperty(prop, out var p) && p.ValueKind != JsonValueKind.Null
            ? (p.ValueKind == JsonValueKind.String ? p.GetString() : p.ToString())
            : null;

    private static string Resumir(string body) =>
        string.IsNullOrWhiteSpace(body) ? "(sem corpo)" : (body.Length > 400 ? body[..400] : body);
}
