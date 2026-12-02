using System.Net;
using System.Net.Http.Json;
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
/// HTTP client for StackLyra ERP SaaS API (albarka-pos / erp.stacklyra.com).
/// Uses HttpOnly cookie jar (stacklyra_session_jwt) persisted via Windows Credential Vault,
/// so it works out of the box with the existing Next.js + Supabase backend without direct DB access.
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
        client.DefaultRequestHeaders.UserAgent.ParseAdd("StackLyra-ERP-WinUI/0.5.0-poc (Windows)");
        client.DefaultRequestHeaders.Accept.ParseAdd("application/json");
        return client;
    }

    private static string NormalizeBaseUrl(string url)
    {
        var clean = (url ?? "").Trim().TrimEnd('/');
        if (string.IsNullOrWhiteSpace(clean))
            return "https://erp.stacklyra.com";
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
        catch
        {
            // Unpackaged or vault-unavailable environments still keep cookie in memory for the run.
        }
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
        catch
        {
            // No saved credential for this server URL.
        }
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

    private async Task<T> SendAsync<T>(HttpMethod method, string relativePath, object? body = null, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(method, relativePath.TrimStart('/'));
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
        => await SendAsync<AuthResponse>(HttpMethod.Get, "api/auth", null, ct);

    public async Task<AuthResponse> SignInAsync(string tenantSlug, string username, string password, CancellationToken ct = default)
    {
        var res = await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new
        {
            tenantSlug = tenantSlug.Trim().ToLowerInvariant(),
            username = username.Trim(),
            password
        }, ct);

        if (res.Authenticated)
            PersistCurrentSessionCookie();

        return res;
    }

    public async Task<AuthResponse> RefreshSessionAsync(CancellationToken ct = default)
    {
        var res = await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new { action = "REFRESH_SESSION" }, ct);
        if (res.Authenticated)
            PersistCurrentSessionCookie();
        return res;
    }

    public async Task SignOutAsync(CancellationToken ct = default)
    {
        try
        {
            await SendAsync<AuthResponse>(HttpMethod.Post, "api/auth", new { action = "LOGOUT" }, ct);
        }
        finally
        {
            ClearPersistedSessionCookie();
        }
    }

    // ---- State & Summary ----
    public Task<WorkspaceState> GetStateAsync(CancellationToken ct = default)
        => SendAsync<WorkspaceState>(HttpMethod.Get, "api/state", null, ct);

    public Task<WorkspaceState> UpdateStateAsync(object payload, CancellationToken ct = default)
        => SendAsync<WorkspaceState>(HttpMethod.Put, "api/state", payload, ct);

    public Task<TenantSummary> GetSummaryAsync(int year, string timeZone = "Asia/Karachi", CancellationToken ct = default)
        => SendAsync<TenantSummary>(HttpMethod.Get, $"api/summary?year={year}&tz={Uri.EscapeDataString(timeZone)}", null, ct);

    // ---- POS Orders ----
    public Task<CreateOrderResponse> CreateOrderAsync(object orderPayload, CancellationToken ct = default)
        => SendAsync<CreateOrderResponse>(HttpMethod.Post, "api/orders", orderPayload, ct);

    public Task<CreateOrderResponse> ReplayOrderJsonAsync(string rawOrderJson, CancellationToken ct = default)
        => SendAsync<CreateOrderResponse>(HttpMethod.Post, "api/orders", rawOrderJson, ct);

    public Task<JournalPage<Order>> GetOrdersPageAsync(string? cursor = null, int limit = 50, string? search = null, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        if (!string.IsNullOrWhiteSpace(search)) qs.Add($"q={Uri.EscapeDataString(search)}");
        return SendAsync<JournalPage<Order>>(HttpMethod.Get, "api/orders?" + string.Join("&", qs), null, ct);
    }

    // ---- Purchasing ----
    public Task<PurchasingView> GetPurchasingAsync(CancellationToken ct = default)
        => SendAsync<PurchasingView>(HttpMethod.Get, "api/purchasing", null, ct);

    public Task<PurchasingView> PostPurchasingAsync(object payload, CancellationToken ct = default)
        => SendAsync<PurchasingView>(HttpMethod.Post, "api/purchasing", payload, ct);

    // ---- ERP Invoices ----
    public Task<JsonElement> PostInvoiceAsync(object payload, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/invoices", payload, ct);

    // ---- Accounting & Khata Ledger ----
    public Task<JournalPage<LedgerEntry>> GetLedgerPageAsync(string? cursor = null, int limit = 100, string? partyId = null, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        if (!string.IsNullOrWhiteSpace(partyId)) qs.Add($"partyId={Uri.EscapeDataString(partyId)}");
        return SendAsync<JournalPage<LedgerEntry>>(HttpMethod.Get, "api/ledger?" + string.Join("&", qs), null, ct);
    }

    public Task<JsonElement> PostLedgerAsync(object payload, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/ledger", payload, ct);

    // ---- Users / HR ----
    public Task<UsersSessionsResponse> GetUserSessionCountsAsync(CancellationToken ct = default)
        => SendAsync<UsersSessionsResponse>(HttpMethod.Get, "api/users?view=sessions", null, ct);

    public Task<JsonElement> PostUserAsync(object payload, CancellationToken ct = default)
        => SendAsync<JsonElement>(HttpMethod.Post, "api/users", payload, ct);

    // ---- Audit ----
    public Task<JournalPage<ImmutableAuditLog>> GetAuditPageAsync(string? cursor = null, int limit = 100, CancellationToken ct = default)
    {
        var qs = new List<string> { $"limit={limit}" };
        if (!string.IsNullOrWhiteSpace(cursor)) qs.Add($"cursor={Uri.EscapeDataString(cursor)}");
        return SendAsync<JournalPage<ImmutableAuditLog>>(HttpMethod.Get, "api/audit?" + string.Join("&", qs), null, ct);
    }
}
