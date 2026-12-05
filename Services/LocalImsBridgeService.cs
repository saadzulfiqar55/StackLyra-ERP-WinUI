using System.Text;
using System.Text.Json;

namespace StackLyra_ERP_WinUI.Services;

public sealed class LocalImsDispatchResult
{
    public bool Ok { get; set; }
    public string? InvoiceNumber { get; set; }
    public string ResponseCode { get; set; } = "100";
    public string? ErrorMessage { get; set; }
}

/// <summary>
/// Native Windows bridge to the local PRA Punjab / FBR Pakistan IMS Windows Service (IMS.exe on localhost:8524).
/// Strict SSRF guard: only permits http(s)://localhost or http(s)://127.0.0.1 endpoints.
/// </summary>
public static class LocalImsBridgeService
{
    public const string DefaultLocalImsUrl = "http://localhost:8524/api/IMSFiscal/GetInvoiceNumberByModel";

    private static readonly HttpClient LocalHttp = new()
    {
        Timeout = TimeSpan.FromSeconds(10)
    };

    public static bool IsSafeLoopbackUrl(string? url)
    {
        if (string.IsNullOrWhiteSpace(url)) return false;
        if (!Uri.TryCreate(url.Trim(), UriKind.Absolute, out var uri)) return false;
        if (uri.Scheme != "http" && uri.Scheme != "https") return false;
        return uri.Host.Equals("localhost", StringComparison.OrdinalIgnoreCase) || uri.Host == "127.0.0.1";
    }

    public static async Task<LocalImsDispatchResult> DispatchToLocalImsAsync(
        JsonElement praPayload,
        string? configuredLocalUrl,
        CancellationToken ct = default)
    {
        var endpoint = string.IsNullOrWhiteSpace(configuredLocalUrl) ? DefaultLocalImsUrl : configuredLocalUrl.Trim();
        if (!IsSafeLoopbackUrl(endpoint))
        {
            return new LocalImsDispatchResult
            {
                Ok = false,
                ErrorMessage = "Local IMS URL must point to localhost or 127.0.0.1."
            };
        }

        try
        {
            using var content = new StringContent(praPayload.GetRawText(), Encoding.UTF8, "application/json");
            using var resp = await LocalHttp.PostAsync(endpoint, content, ct);
            var raw = await resp.Content.ReadAsStringAsync(ct);

            if (!resp.IsSuccessStatusCode)
            {
                return new LocalImsDispatchResult
                {
                    Ok = false,
                    ResponseCode = ((int)resp.StatusCode).ToString(),
                    ErrorMessage = $"Local IMS returned HTTP {(int)resp.StatusCode}: {raw}"
                };
            }

            using var doc = JsonDocument.Parse(raw);
            string? inv = null;
            string code = "100";

            if (doc.RootElement.TryGetProperty("InvoiceNumber", out var invProp) && invProp.ValueKind == JsonValueKind.String)
                inv = invProp.GetString()?.Trim();
            else if (doc.RootElement.TryGetProperty("invoiceNumber", out var invLower) && invLower.ValueKind == JsonValueKind.String)
                inv = invLower.GetString()?.Trim();

            if (doc.RootElement.TryGetProperty("Code", out var codeProp))
                code = codeProp.ToString().Trim();

            if (string.IsNullOrWhiteSpace(inv))
            {
                return new LocalImsDispatchResult
                {
                    Ok = false,
                    ResponseCode = code,
                    ErrorMessage = $"Local IMS responded without an official InvoiceNumber ({raw})."
                };
            }

            return new LocalImsDispatchResult
            {
                Ok = true,
                InvoiceNumber = inv,
                ResponseCode = string.IsNullOrWhiteSpace(code) ? "100" : code
            };
        }
        catch (Exception ex)
        {
            return new LocalImsDispatchResult
            {
                Ok = false,
                ErrorMessage = $"Could not reach Local IMS ({endpoint}): {ex.Message}"
            };
        }
    }

    public static async Task<(bool ok, string detail)> ProbeLocalImsAsync(string? configuredLocalUrl, CancellationToken ct = default)
    {
        var endpoint = string.IsNullOrWhiteSpace(configuredLocalUrl) ? DefaultLocalImsUrl : configuredLocalUrl.Trim();
        if (!IsSafeLoopbackUrl(endpoint))
            return (false, "Invalid loopback URL (must be localhost or 127.0.0.1)");

        try
        {
            using var req = new HttpRequestMessage(HttpMethod.Options, endpoint);
            using var resp = await LocalHttp.SendAsync(req, ct);
            return ((int)resp.StatusCode < 500, $"Local IMS responded (HTTP {(int)resp.StatusCode})");
        }
        catch (Exception ex)
        {
            return (false, $"Local IMS unreachable on this PC ({ex.Message})");
        }
    }
}
