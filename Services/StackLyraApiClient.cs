using System.Net;
using System.Text;
using System.Text.Json;
using StackLyra_ERP_WinUI.Models;
using Windows.Security.Credentials;

namespace StackLyra_ERP_WinUI.Services;

public sealed class ApiException : Exception
{
    public HttpStatusCode StatusCode { get; }
    public string? ErrorCode { get; }

    public ApiException(HttpStatusCode statusCode, string message, string? errorCode = null)
        : base(message)
    {
        StatusCode = statusCode;
        ErrorCode = errorCode;
    }
}

/// <summary>
/// HTTP client for the StackLyra ERP SaaS API (v0.9.1).
/// Uses an HttpOnly cookie jar (stacklyra_session_jwt) persisted via Windows Credential Vault,
/// standard Idempotency-Key HTTP headers on mutations, and handles 401 session revocation cleanly.
/// </summary>
public sealed class StackLyraApiClient
{
    private const string VaultResource = "StackLyraErpWinUI_Session";
    private const string VaultCookieKey = "session_cookie";
    private const string CookieName = "stacklyra_session_jwt";

    private readonly CookieContainer _cookies = new();
    private HttpClient _http;
    private string _baseUrl;

    public static readonly JsonSerializerOptions JsonOptions = new()
    {
        PropertyNameCaseInsensitive = true,
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        DefaultIgnoreCondition = System.Text.Json.Serialization.JsonIgnoreCondition.WhenWritingNull
    };

    public string BaseUrl => _baseUrl;

    /// <summary>Raised when a protected API call returns 401 Unauthorized (e.g. revoked from Web ERP).</summary>
    public event Action<string>? UnauthorizedDetected;

    public StackLyraApiClient(string baseUrl = AppConfig.ApiBaseUrl)
    {
        _baseUrl = NormalizeBaseUrl(baseUrl);
        _http = BuildClient(_baseUrl);
        RestorePersistedSessionCookie();
    }

    public void SetBaseUrl(string url)
    {
        var normalized = NormalizeBaseUrl(url);
        if (string.Equals(normalized, _baseUrl, StringComparison.OrdinalIgnoreCase))
            return;

        _baseUrl = normalized;
        _http.Dispose();
        _http = BuildClient(_baseUrl);
        RestorePersistedSessionCookie();
    }

    private HttpClient BuildClient(string baseUrl)
    {
        var handler = new HttpClientHandler
        {
            CookieContainer = _cookies,
            UseCookies = true,
            AutomaticDecompression = DecompressionMethods.GZip | DecompressionMethods.Deflate
        };

        var client = new HttpClient(handler)
        {
            BaseAddress = new Uri(baseUrl + "/"),
            Timeout = TimeSpan.FromSeconds(25)
        };
        client.DefaultRequestHeaders.UserAgent.ParseAdd($"StackLyra-ERP-WinUI/{AppConfig.AppVersion} (Windows)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    private static string NormalizeBaseUrl(string url)
    {
        var clean = (url ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(clean))
            return AppConfig.ApiBaseUrl;
        if (!clean.StartsWith("http://", StringComparison.OrdinalIgnoreCase) &&
            !clean.StartsWith("https://", StringComparison.OrdinalIgnoreCase))
        {
            clean = "https://" + clean;
        }
        return clean;
    }

    private void PersistCurrentSessionCookie()
    {
        try
        {
            var uri = new Uri(_baseUrl);
            var cookie = _cookies.GetCookies(uri)[CookieName];
            if (cookie == null || string.IsNullOrWhiteSpace(cookie.Value))
                return;

            var vault = new PasswordVault();
            ClearVaultEntries(vault);
            vault.Add(new PasswordCredential(VaultResource, $"{_baseUrl}|{VaultCookieKey}", cookie.Value));
        }
        catch { }
    }

    private void RestorePersistedSessionCookie()
    {
        try
        {
            var vault = new PasswordVault();
            var cred = vault.Retrieve(VaultResource, $"{_baseUrl}|{VaultCookieKey}");
            if (!string.IsNullOrWhiteSpace(cred?.Password))
            {
                _cookies.Add(new Uri(_baseUrl), new Cookie(CookieName, cred.Password, "/"));
            }
        }
        catch { }
    }

    public void ClearPersistedSessionCookie()
    {
        try
        {
            var vault = new PasswordVault();
            ClearVaultEntries(vault);
        }
        catch { }

        try
        {
            var uri = new Uri(_baseUrl);
            foreach (Cookie c in _cookies.GetCookies(uri))
                c.Expired = true;
        }
        catch { }
    }

    private static void ClearVaultEntries(PasswordVault vault)
    {
        try
        {
            foreach (var item in vault.FindAllByResource(VaultResource))
                vault.Remove(item);
        }
        catch { }
    }

    private async Task<T> SendAsync<T>(
        HttpMethod method,
        string relativePath,
        object? body = null,
        string? idempotencyKey = null,
        CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(method, relativePath.TrimStart('/'));
        if (!string.IsNullOrWhiteSpace(idempotencyKey))
            req.Headers.TryAddWithoutValidation("Idempotency-Key", idempotencyKey.Trim());

        if (body != null)
        {
            if (body is string rawJson)
                req.Content = new StringContent(rawJson, Encoding.UTF8, "application/json");
            else
                req.Content = new StringContent(JsonSerializer.Serialize(body, JsonOptions), Encoding.UTF8, "application/json");
        }

        using var resp = await _http.SendAsync(req, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);

        if (!resp.IsSuccessStatusCode)
        {
            string message = $"HTTP {(int)resp.StatusCode} ({resp.ReasonPhrase})";
            string? code = null;
            try
            {
                using var doc = JsonDocument.Parse(text);
                if (doc.RootElement.TryGetProperty("error", out var errProp) && errProp.ValueKind == JsonValueKind.String)
                    message = errProp.GetString() ?? message;
                if (doc.RootElement.TryGetProperty("code", out var codeProp) && codeProp.ValueKind == JsonValueKind.String)
                    code = codeProp.GetString();
            }
            catch { }

            if (resp.StatusCode == HttpStatusCode.Unauthorized &&
                !relativePath.TrimStart('/').StartsWith("api/auth", StringComparison.OrdinalIgnoreCase))
            {
                ClearPersistedSessionCookie();
                UnauthorizedDetected?.Invoke(message);
            }

            throw new ApiException(resp.StatusCode, message, code);
        }

        if (string.IsNullOrWhiteSpace(text))
            return Activator.CreateInstance<T>();

        var parsed = JsonSerializer.Deserialize<T>(text, JsonOptions);
        return parsed ?? throw new ApiException(resp.StatusCode, "Empty or invalid JSON response from server.");
    }

    // ---- Health ----
    public async Task<bool> PingHealthAsync(CancellationToken ct = default)
    {
        try
        {
            using var resp = await _http.GetAsync("api/health", ct);
            return resp.IsSuccessStatusCode;
        }
        catch
        {
            return false;
        }
    }

    // ---- Auth ----
    public async Task<AuthResponse> CheckSessionAsync(CancellationToken ct = default)
        => await SendAsync<AuthResponse>(HttpMethod.Get, "api/auth", null, null, ct);

    public async Task<AuthResponse> SignInAsync(string tenantSlug, string username, string password, CancellationToken ct = default)
    {
        var res = await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new
        {
            tenantSlug = tenantSlug.Trim().ToLowerInvariant(),
            username = username.Trim(),
            password
        }, null, ct);

        if (res.Authenticated)
            PersistCurrentSessionCookie();

        return res;
    }

    public async Task<AuthResponse> RefreshSessionAsync(CancellationToken ct = default)
    {
        var res = await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new { action = "REFRESH_SESSION" }, null, ct);
        if (res.Authenticated)
            PersistCurrentSessionCookie();
        return res;
    }

    public async Task SignOutAsync(CancellationToken ct = default)
    {
        try
        {
            await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new { action = "LOGOUT" }, null, ct);
        }
        finally
        {
            ClearPersistedSessionCookie();
        }
    }

    // ---- State & Summary ----
    public Task<WorkspaceState> GetStateAsync(CancellationToken ct = default)
        => SendAsync<WorkspaceState>(HttpMethod.Get, "api/state", null, null, ct);

    public Task<WorkspaceState> UpdateStateAsync(object payload, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<WorkspaceState>(HttpMethod.Put, "api/state", payload, idempotencyKey ?? $"winui-state-{Guid.NewGuid():N}", ct);

    public Task<TenantSummary> GetSummaryAsync(int year, string timeZone = "Asia/Karachi", CancellationToken ct = default)
        => SendAsync<TenantSummary>(HttpMethod.Get, $"api/summary?year={year}&tz={Uri.EscapeDataString(timeZone)}", null, null, ct);

    // ---- POS Orders, Void & PRA/FBR Sync ----
    public Task<CreateOrderResponse> CreateOrderAsync(object orderPayload, string idempotencyKey, CancellationToken ct = default)
        => SendAsync<CreateOrderResponse>(HttpMethod.Post, "api/orders", orderPayload, idempotencyKey, ct);

    public Task<CreateOrderResponse> ReplayOrderJsonAsync(string rawOrderJson, string idempotencyKey, CancellationToken ct = default)
        => SendAsync<CreateOrderResponse>(HttpMethod.Post, "api/orders", rawOrderJson, idempotencyKey, ct);

    public Task<VoidOrderResponse> VoidOrderAsync(string orderId, string reason, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<VoidOrderResponse>(
            HttpMethod.Post,
            "api/orders/void",
            new { orderId, reason },
            idempotencyKey ?? $"winui-void-{orderId}-{Guid.NewGuid():N}",
            ct);

    public Task<PraTestConnectionResponse> TestPraConnectionAsync(CancellationToken ct = default)
        => SendAsync<PraTestConnectionResponse>(HttpMethod.Post, "api/orders/pra-sync", new { action = "TEST_CONNECTION" }, null, ct);

    public Task<PraSyncResponse> RetryPraCloudAsync(string orderId, CancellationToken ct = default)
        => SendAsync<PraSyncResponse>(
            HttpMethod.Post,
            "api/orders/pra-sync",
            new { action = "RETRY_CLOUD", orderId },
            $"winui-pra-retry-{orderId}-{Guid.NewGuid():N}",
            ct);

    public Task<PraSyncResponse> StampLocalImsAsync(string orderId, string praInvoiceNumber, string responseCode = "100", CancellationToken ct = default)
        => SendAsync<PraSyncResponse>(
            HttpMethod.Post,
            "api/orders/pra-sync",
            new { action = "STAMP_LOCAL", orderId, praInvoiceNumber, responseCode },
            $"winui-pra-local-{orderId}-{praInvoiceNumber}",
            ct);

    public Task<JournalPage<Order>> GetOrdersPageAsync(
        string? cursor = null,
        int limit = 50,
        string? search = null,
        string? fromIso = null,
        string? toIso = null,
        CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"q={Uri.EscapeDataString(search)}");
        if (!string.IsNullOrWhiteSpace(fromIso)) qs.Add($"from={Uri.EscapeDataString(fromIso)}");
        if (!string.IsNullOrWhiteSpace(toIso)) qs.Add($"to={Uri.EscapeDataString(toIso)}");
        return SendAsync<JournalPage<Order>>(HttpMethod.Get, "api/orders?" + string.Join("&", qs), null, null, ct);
    }

    public async Task<string> ExportOrdersCsvAsync(string? fromIso = null, string? toIso = null, CancellationToken ct = default)
    {
        var qs = new List<string>();
        if (!string.IsNullOrWhiteSpace(fromIso)) qs.Add($"from={Uri.EscapeDataString(fromIso)}");
        if (!string.IsNullOrWhiteSpace(toIso)) qs.Add($"to={Uri.EscapeDataString(toIso)}");
        var path = qs.Count > 0 ? "api/orders/export?" + string.Join("&", qs) : "api/orders/export";

        using var resp = await _http.GetAsync(path, ct);
        var text = await resp.Content.ReadAsStringAsync(ct);
        if (!resp.IsSuccessStatusCode)
        {
            if (resp.StatusCode == HttpStatusCode.Unauthorized)
            {
                ClearPersistedSessionCookie();
                UnauthorizedDetected?.Invoke("Session expired");
            }
            throw new ApiException(resp.StatusCode, $"Export failed (HTTP {(int)resp.StatusCode}).");
        }
        return text;
    }

    // ---- Purchasing ----
    public Task<PurchasingView> GetPurchasingAsync(CancellationToken ct = default)
        => SendAsync<PurchasingView>(HttpMethod.Get, "api/purchasing", null, null, ct);

    public Task<PurchasingView> PostPurchasingAsync(object payload, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<PurchasingView>(HttpMethod.Post, "api/purchasing", payload, idempotencyKey ?? $"winui-po-{Guid.NewGuid():N}", ct);

    // ---- ERP Invoices ----
    public Task<JsonElement> PostInvoiceAsync(object payload, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/invoices", payload, idempotencyKey ?? $"winui-inv-{Guid.NewGuid():N}", ct);

    // ---- Accounting & Khata Ledger ----
    public Task<JournalPage<LedgerEntry>> GetLedgerPageAsync(string? cursor = null, int limit = 100, string? partyId = null, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        if (!string.IsNullOrWhiteSpace(partyId)) qs.Add($"partyId={Uri.EscapeDataString(partyId)}");
        return SendAsync<JournalPage<LedgerEntry>>(HttpMethod.Get, "api/ledger?" + string.Join("&", qs), null, null, ct);
    }

    public Task<JsonElement> PostLedgerAsync(object payload, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/ledger", payload, idempotencyKey ?? $"winui-led-{Guid.NewGuid():N}", ct);

    // ---- Users / HR ----
    public Task<UsersSessionsResponse> GetUserSessionCountsAsync(CancellationToken ct = default)
        => SendAsync<UsersSessionsResponse>(HttpMethod.Get, "api/users?view=sessions", null, null, ct);

    public Task<JsonElement> PostUserAsync(object payload, string? idempotencyKey = null, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/users", payload, idempotencyKey ?? $"winui-usr-{Guid.NewGuid():N}", ct);

    // ---- Audit ----
    public Task<JournalPage<ImmutableAuditLog>> GetAuditPageAsync(string? cursor = null, int limit = 100, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        return SendAsync<JournalPage<ImmutableAuditLog>>(HttpMethod.Get, "api/audit?" + string.Join("&", qs), null, null, ct);
    }
}
