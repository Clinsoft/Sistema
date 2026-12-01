using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using Microsoft.Extensions.Configuration;

namespace Sistema.Infrastructure.Services;

/// <summary>
/// Integração com a e.Rede (Rede/Itaú) para cobrança ONLINE — Pix (QR/copia-e-cola) e,
/// em seguida, cartão via Link de Pagamento hospedado. Autenticação OAuth 2.0
/// (client_credentials → Bearer, cache de 24 min). Credenciais e ambiente lidos da
/// configuração do servidor (nunca no código/repositório):
///   Rede:Ambiente        = "sandbox" | "producao"
///   Rede:ClientId        = PV / clientId
///   Rede:ClientSecret    = token / clientSecret
///   Rede:TokenUrl        = (opcional) sobrescreve o endpoint OAuth
///   Rede:TransactionsUrl = (opcional) sobrescreve o endpoint de transações
/// </summary>
public class RedeCobrancaService(HttpClient http, IConfiguration config)
{
    public bool Configurado =>
        !string.IsNullOrWhiteSpace(config["Rede:ClientId"]) &&
        !string.IsNullOrWhiteSpace(config["Rede:ClientSecret"]);

    public bool EhSandbox =>
        !string.Equals(config["Rede:Ambiente"], "producao", StringComparison.OrdinalIgnoreCase);

    private string TokenUrl => config["Rede:TokenUrl"]
        ?? "https://api.userede.com.br/redelabs/oauth2/token";

    private string TransactionsUrl => config["Rede:TransactionsUrl"]
        ?? (EhSandbox
            ? "https://sandbox-erede.useredecloud.com.br/v2/transactions"
            : "https://api.userede.com.br/erede/v2/transactions");

    // Cache do access_token por clientId (OAuth dura ~24 min; renovamos com folga).
    private static readonly Dictionary<string, (string Token, DateTime Exp)> _tokenCache = new();
    private static readonly SemaphoreSlim _tokenLock = new(1, 1);

    public record PixCriado(string Tid, string CopiaCola, string? QrCodeImageBase64,
        string ReturnCode, string ReturnMessage);

    /// <summary>Gera uma cobrança Pix (QR Code) na e.Rede.</summary>
    /// <param name="reference">Código do pedido no nosso sistema (até 50, sem especiais).</param>
    /// <param name="valorCentavos">Valor em centavos (ex.: R$ 10,00 = 1000).</param>
    /// <param name="expiraEm">Expiração do QR (máx. 15 dias à frente).</param>
    public async Task<PixCriado> CriarPixAsync(string reference, long valorCentavos,
        DateTime expiraEm, CancellationToken ct = default)
    {
        GarantirConfigurado();
        if (valorCentavos <= 0) throw new ArgumentException("Valor inválido.", nameof(valorCentavos));

        var payload = new
        {
            kind = "Pix",
            reference,
            amount = valorCentavos,
            qrCode = new { dateTimeExpiration = expiraEm.ToString("yyyy-MM-ddTHH:mm:ss") },
        };

        using var doc = await EnviarAsync(HttpMethod.Post, TransactionsUrl, payload, ct);
        var root = doc.RootElement;

        var returnCode = Txt(root, "returnCode") ?? "";
        var returnMessage = Txt(root, "returnMessage") ?? "";
        var tid = Txt(root, "tid") ?? "";
        string? copiaCola = null, imagem = null;
        if (root.TryGetProperty("qrCodeResponse", out var qr) && qr.ValueKind == JsonValueKind.Object)
        {
            copiaCola = Txt(qr, "qrCodeData");
            imagem = Txt(qr, "qrCodeImage");
        }

        // returnCode "00" normalmente indica sucesso na solicitação do QR.
        if (string.IsNullOrEmpty(copiaCola))
            throw new InvalidOperationException(
                $"Rede não retornou o QR Pix (returnCode {returnCode}: {returnMessage}).");

        return new PixCriado(tid, copiaCola, imagem, returnCode, returnMessage);
    }

    public record StatusCobranca(string Status, string ReturnCode, string ReturnMessage);

    /// <summary>Consulta o status de uma transação pelo TID. status: Approved/Pending/Canceled/Denied.</summary>
    public async Task<StatusCobranca> ConsultarStatusAsync(string tid, CancellationToken ct = default)
    {
        GarantirConfigurado();
        using var doc = await EnviarAsync(HttpMethod.Get, $"{TransactionsUrl}/{tid}", null, ct);
        var root = doc.RootElement;
        // A consulta pode trazer o status no nível raiz ou dentro de "authorization".
        var status = Txt(root, "status");
        if (status is null && root.TryGetProperty("authorization", out var aut) && aut.ValueKind == JsonValueKind.Object)
            status = Txt(aut, "status");
        return new StatusCobranca(status ?? "Pending", Txt(root, "returnCode") ?? "", Txt(root, "returnMessage") ?? "");
    }

    // ── infraestrutura ───────────────────────────────────────────────────────

    private void GarantirConfigurado()
    {
        if (!Configurado)
            throw new InvalidOperationException(
                "Integração Rede não configurada. Defina Rede:ClientId e Rede:ClientSecret no servidor.");
    }

    private async Task<JsonDocument> EnviarAsync(HttpMethod metodo, string url, object? payload, CancellationToken ct)
    {
        var token = await ObterTokenAsync(ct);
        using var req = new HttpRequestMessage(metodo, url);
        req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", token);
        req.Headers.Accept.Add(new MediaTypeWithQualityHeaderValue("application/json"));
        if (payload is not null)
            req.Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json");

        using var resp = await http.SendAsync(req, ct);
        var body = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
            throw new InvalidOperationException($"Erro da Rede ({(int)resp.StatusCode}): {Resumir(body)}");
        return JsonDocument.Parse(string.IsNullOrWhiteSpace(body) ? "{}" : body);
    }

    private async Task<string> ObterTokenAsync(CancellationToken ct)
    {
        var clientId = config["Rede:ClientId"]!;
        var clientSecret = config["Rede:ClientSecret"]!;

        lock (_tokenCache)
        {
            if (_tokenCache.TryGetValue(clientId, out var c) && c.Exp > DateTime.UtcNow)
                return c.Token;
        }

        await _tokenLock.WaitAsync(ct);
        try
        {
            lock (_tokenCache)
            {
                if (_tokenCache.TryGetValue(clientId, out var c) && c.Exp > DateTime.UtcNow)
                    return c.Token;
            }

            var basic = Convert.ToBase64String(Encoding.UTF8.GetBytes($"{clientId}:{clientSecret}"));
            using var req = new HttpRequestMessage(HttpMethod.Post, TokenUrl)
            {
                Content = new FormUrlEncodedContent(new[]
                {
                    new KeyValuePair<string, string>("grant_type", "client_credentials"),
                }),
            };
            req.Headers.Authorization = new AuthenticationHeaderValue("Basic", basic);

            using var resp = await http.SendAsync(req, ct);
            var body = await resp.Content.ReadAsStringAsync(ct);
            if (!resp.IsSuccessStatusCode)
                throw new InvalidOperationException($"Falha ao autenticar na Rede ({(int)resp.StatusCode}): {Resumir(body)}");

            using var doc = JsonDocument.Parse(body);
            var token = doc.RootElement.GetProperty("access_token").GetString()!;
            var expiresIn = doc.RootElement.TryGetProperty("expires_in", out var e) && e.TryGetInt32(out var s) ? s : 1440;
            // Renova com folga (o token vale ~24 min; expiramos 3 min antes).
            var exp = DateTime.UtcNow.AddSeconds(Math.Max(60, expiresIn - 180));
            lock (_tokenCache) { _tokenCache[clientId] = (token, exp); }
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
