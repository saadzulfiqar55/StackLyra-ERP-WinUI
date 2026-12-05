using System.Net;
using Microsoft.UI.Xaml;
using StackLyra_ERP_WinUI.Models;

namespace StackLyra_ERP_WinUI.Services;

/// <summary>
/// Central application store holding the active SaaS tenant session, workspace state,
/// RBAC permission matrix, subscription entitlement state, and user-bound offline outbox sync.
/// </summary>
public sealed class AppSessionStore
{
    public static AppSessionStore Current { get; } = new();

    public StackLyraApiClient Api { get; }
    public OfflineStoreService OfflineStore { get; }

    public TenantOrganization? Tenant { get; private set; }
    public UserProfile? CurrentUser { get; private set; }
    public ActiveSession? Session { get; private set; }
    public WorkspaceState? State { get; private set; }
    public TenantSummary? Summary { get; private set; }
    public bool IsOnline { get; private set; } = true;
    public int PendingOutboxCount { get; private set; }
    public int FailedOutboxCount { get; private set; }
    public string LastSyncMessage { get; private set; } = "Not synced yet";
    public string? PendingSignInNotice { get; set; }

    public event Action? StateChanged;
    public event Action<string>? SessionExpired;

    private static readonly Dictionary<string, HashSet<string>> RolePermissions = new(StringComparer.OrdinalIgnoreCase)
    {
        ["ADMIN"] = new(StringComparer.OrdinalIgnoreCase)
        {
            "pos:sale:create", "pos:sale:void", "pos:discount:override",
            "inventory:view", "inventory:adjust", "inventory:archive",
            "invoices:delete",
            "accounting:ledger:view", "accounting:journal:post", "accounting:journal:reverse", "accounting:period:close",
            "settings:pra:manage", "users:manage",
            "purchasing:manage", "purchasing:receive"
        },
        ["MANAGER"] = new(StringComparer.OrdinalIgnoreCase)
        {
            "pos:sale:create", "pos:discount:override",
            "inventory:view", "inventory:adjust",
            "purchasing:manage", "purchasing:receive"
        },
        ["CASHIER"] = new(StringComparer.OrdinalIgnoreCase)
        {
            "pos:sale:create", "inventory:view"
        }
    };

    private AppSessionStore()
    {
        OfflineStore = new OfflineStoreService();
        Api = new StackLyraApiClient(AppConfig.ApiBaseUrl);
        Api.UnauthorizedDetected += OnUnauthorizedDetected;
    }

    private void OnUnauthorizedDetected(string reason)
    {
        if (Tenant == null && CurrentUser == null) return;
        Tenant = null;
        CurrentUser = null;
        Session = null;
        State = null;
        Summary = null;
        PendingOutboxCount = 0;
        FailedOutboxCount = 0;
        PendingSignInNotice = "Your session expired or was signed out from another device. Please sign in again.";
        NotifyChanged();
        SessionExpired?.Invoke(reason);
    }

    public string ServerUrl => Api.BaseUrl;

    public string SavedTenantSlug
    {
        get => OfflineStore.GetSetting("last_tenant_slug") ?? "";
        set => OfflineStore.SetSetting("last_tenant_slug", value.Trim().ToLowerInvariant());
    }

    public ElementTheme SavedTheme
    {
        get => OfflineStore.GetSetting("app_theme") switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        set => OfflineStore.SetSetting("app_theme", value.ToString());
    }

    public bool IsSubscriptionReadOnly
    {
        get
        {
            if (Tenant == null) return false;
            if (Tenant.Status is "SUSPENDED" or "PAST_DUE") return true;
            var sub = Tenant.Subscription;
            if (sub != null && !string.IsNullOrWhiteSpace(sub.CurrentPeriodEnd) &&
                DateTimeOffset.TryParse(sub.CurrentPeriodEnd, out var endDt) &&
                endDt < DateTimeOffset.UtcNow &&
                Tenant.Status == "TRIALING")
            {
                return true;
            }
            return false;
        }
    }

    public bool HasPermission(string permission)
    {
        if (CurrentUser == null) return false;
        if (CurrentUser.GranularPermissions != null && CurrentUser.GranularPermissions.Contains(permission, StringComparer.OrdinalIgnoreCase))
            return true;
        return RolePermissions.TryGetValue(CurrentUser.Role, out var perms) && perms.Contains(permission);
    }

    public async Task<bool> TryRestoreSessionAsync()
    {
        try
        {
            var auth = await Api.CheckSessionAsync();
            if (auth.Authenticated && auth.User != null && auth.Tenant != null)
            {
                ApplyAuth(auth);
                await RefreshWorkspaceAsync();
                return true;
            }
        }
        catch { }
        return false;
    }

    public async Task<AuthResponse> SignInAsync(string tenantSlug, string username, string password)
    {
        var auth = await Api.SignInAsync(tenantSlug, username, password);
        if (auth.Authenticated && auth.User != null && auth.Tenant != null)
        {
            SavedTenantSlug = tenantSlug;
            ApplyAuth(auth);
            await RefreshWorkspaceAsync();
        }
        return auth;
    }

    private void ApplyAuth(AuthResponse auth)
    {
        Tenant = auth.Tenant;
        CurrentUser = auth.User;
        Session = auth.ActiveSession;
        UpdateOutboxCount();
        NotifyChanged();
    }

    public async Task RefreshWorkspaceAsync()
    {
        if (Tenant == null) return;
        try
        {
            var stateTask = Api.GetStateAsync();
            var summaryTask = Api.GetSummaryAsync(DateTime.Now.Year, "Asia/Karachi");
            await Task.WhenAll(stateTask, summaryTask);

            State = stateTask.Result;
            Summary = summaryTask.Result;
            if (State.Tenant != null) Tenant = State.Tenant;
            IsOnline = true;
            LastSyncMessage = $"Synced at {DateTime.Now:HH:mm:ss}";
            OfflineStore.SaveWorkspaceCache(Tenant.Id, State);
        }
        catch (HttpRequestException)
        {
            IsOnline = false;
            State ??= OfflineStore.LoadWorkspaceCache(Tenant.Id);
            LastSyncMessage = "Offline — using local SQLite cache";
        }
        catch (TaskCanceledException)
        {
            IsOnline = false;
            State ??= OfflineStore.LoadWorkspaceCache(Tenant.Id);
            LastSyncMessage = "Server timeout — using local SQLite cache";
        }

        UpdateOutboxCount();
        NotifyChanged();
    }

    public void ApplyUpdatedState(WorkspaceState newState)
    {
        State = newState;
        if (newState.Tenant != null) Tenant = newState.Tenant;
        IsOnline = true;
        LastSyncMessage = $"Updated at {DateTime.Now:HH:mm:ss}";
        if (Tenant != null)
            OfflineStore.SaveWorkspaceCache(Tenant.Id, newState);
        UpdateOutboxCount();
        NotifyChanged();
    }

    public async Task<(int synced, int retrying, int failed)> SyncOfflineOutboxAsync()
    {
        if (Tenant == null || CurrentUser == null) return (0, 0, 0);
        var pending = OfflineStore.ListPendingOrders(Tenant.Id, CurrentUser.Id, includeFailed: false);
        int synced = 0, retrying = 0, failed = 0;

        foreach (var item in pending)
        {
            try
            {
                var resp = await Api.ReplayOrderJsonAsync(item.PayloadJson, item.IdempotencyKey);
                OfflineStore.MarkOrderSynced(item.RowId);
                if (resp.Db != null)
                    State = resp.Db;
                synced++;
            }
            catch (ApiException ex) when ((int)ex.StatusCode >= 400 && (int)ex.StatusCode < 500 && ex.StatusCode != HttpStatusCode.RequestTimeout && (int)ex.StatusCode != 429)
            {
                // Durable rejection (e.g. insufficient stock, locked period, 409 mismatch) — move to FAILED for review
                OfflineStore.MarkOrderFailed(item.RowId, ex.Message);
                failed++;
            }
            catch (Exception ex)
            {
                OfflineStore.MarkOrderRetry(item.RowId, ex.Message);
                retrying++;
            }
        }

        if (synced > 0)
        {
            IsOnline = true;
            await RefreshWorkspaceAsync();
        }
        else
        {
            UpdateOutboxCount();
            NotifyChanged();
        }
        return (synced, retrying, failed);
    }

    public void UpdateOutboxCount()
    {
        if (Tenant == null || CurrentUser == null)
        {
            PendingOutboxCount = 0;
            FailedOutboxCount = 0;
            return;
        }
        var all = OfflineStore.ListPendingOrders(Tenant.Id, CurrentUser.Id, includeFailed: true);
        PendingOutboxCount = all.Count(x => x.Status is "PENDING" or "RETRY");
        FailedOutboxCount = all.Count(x => x.Status == "FAILED");
    }

    public async Task SignOutAsync()
    {
        await Api.SignOutAsync();
        Tenant = null;
        CurrentUser = null;
        Session = null;
        State = null;
        Summary = null;
        PendingOutboxCount = 0;
        FailedOutboxCount = 0;
        NotifyChanged();
    }

    public void NotifyChanged() => StateChanged?.Invoke();
}
