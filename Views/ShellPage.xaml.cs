using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class ShellPage : Page
{
    private readonly List<(string Label, string Tag, string? Permission)> _navCatalog = new()
    {
        ("Dashboard", "dashboard", null),
        ("POS Terminal", "pos", "pos:sale:create"),
        ("Sales & Orders", "sales", "pos:sale:create"),
        ("Inventory", "inventory", null),
        ("Purchasing", "purchasing", "purchasing:manage"),
        ("Invoices", "invoices", null),
        ("Accounting & Khata", "accounting", "accounting:ledger:view"),
        ("People & HR", "hr", "inventory:adjust"),
        ("Reports & Audit", "reports", null),
        ("Settings", "settings", null)
    };

    public ShellPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStoreStateChanged;
        AppSessionStore.Current.SessionExpired += OnSessionExpired;
        ApplyRbacAndHeader();
        UpdateProfileFooterLayout(NavView.IsPaneOpen);

        NavView.SelectedItem = NavDashboard;
        ContentFrame.Navigate(typeof(DashboardPage));
    }

    private void OnNavPaneOpening(NavigationView sender, object args) => UpdateProfileFooterLayout(true);
    private void OnNavPaneClosing(NavigationView sender, NavigationViewPaneClosingEventArgs args) => UpdateProfileFooterLayout(false);
    private void OnNavDisplayModeChanged(NavigationView sender, NavigationViewDisplayModeChangedEventArgs args) => UpdateProfileFooterLayout(sender.IsPaneOpen);

    private void UpdateProfileFooterLayout(bool isExpanded)
    {
        if (ProfileFooterButton == null) return;
        if (isExpanded)
        {
            ProfileFooterButton.Width = double.NaN;
            ProfileFooterButton.Height = double.NaN;
            ProfileFooterButton.HorizontalAlignment = HorizontalAlignment.Stretch;
            ProfileFooterButton.HorizontalContentAlignment = HorizontalAlignment.Stretch;
            ProfileFooterButton.Padding = new Thickness(8, 6, 8, 6);
            ProfileButtonGrid.ColumnSpacing = 10;
            ProfileTextCol.Width = new GridLength(1, GridUnitType.Star);
            ProfileChevronCol.Width = GridLength.Auto;
            ProfileDetailsPanel.Visibility = Visibility.Visible;
            ProfileChevronIcon.Visibility = Visibility.Visible;
            UserAvatar.Width = 28;
            UserAvatar.Height = 28;
        }
        else
        {
            ProfileFooterButton.Width = 40;
            ProfileFooterButton.Height = 40;
            ProfileFooterButton.HorizontalAlignment = HorizontalAlignment.Center;
            ProfileFooterButton.HorizontalContentAlignment = HorizontalAlignment.Center;
            ProfileFooterButton.Padding = new Thickness(0);
            ProfileButtonGrid.ColumnSpacing = 0;
            ProfileTextCol.Width = new GridLength(0);
            ProfileChevronCol.Width = new GridLength(0);
            ProfileDetailsPanel.Visibility = Visibility.Collapsed;
            ProfileChevronIcon.Visibility = Visibility.Collapsed;
            UserAvatar.Width = 26;
            UserAvatar.Height = 26;
        }
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStoreStateChanged;
        AppSessionStore.Current.SessionExpired -= OnSessionExpired;
    }

    private void OnSessionExpired(string _)
    {
        DispatcherQueue.TryEnqueue(() => MainWindow.Instance?.NavigateToSignIn());
    }

    private void OnStoreStateChanged()
    {
        DispatcherQueue.TryEnqueue(ApplyRbacAndHeader);
    }

    private void ApplyRbacAndHeader()
    {
        var store = AppSessionStore.Current;
        var tenant = store.Tenant;
        var user = store.CurrentUser;

        if (tenant != null)
            MainWindow.Instance?.SetTitleSubtitle($"{tenant.DisplayTitle} · {tenant.PlanId.ToUpperInvariant()}");

        UserNameText.Text = user?.Name ?? "Signed In";
        UserAvatar.DisplayName = user?.Name ?? "StackLyra";
        UserAvatar.Initials = string.IsNullOrWhiteSpace(user?.AvatarInitials) ? "SL" : user.AvatarInitials;
        WorkspaceMetaText.Text = user != null && tenant != null
            ? $"{user.Role} · {tenant.Slug}"
            : "Workspace";
        ToolTipService.SetToolTip(
            ProfileFooterButton,
            user != null && tenant != null
                ? $"{user.Name} ({user.Role}) · {tenant.DisplayTitle}"
                : "Account & workspace menu");

        // RBAC-filtered NavigationView items
        NavPos.Visibility = store.HasPermission("pos:sale:create") ? Visibility.Visible : Visibility.Collapsed;
        NavSales.Visibility = store.HasPermission("pos:sale:create") ? Visibility.Visible : Visibility.Collapsed;
        NavPurchasing.Visibility = store.HasPermission("purchasing:manage") ? Visibility.Visible : Visibility.Collapsed;
        NavAccounting.Visibility = store.HasPermission("accounting:ledger:view") ? Visibility.Visible : Visibility.Collapsed;
        NavHr.Visibility = store.HasPermission("inventory:adjust") ? Visibility.Visible : Visibility.Collapsed;

        // Native InfoBadge for queued/failed offline POS orders
        int totalOutbox = store.PendingOutboxCount + store.FailedOutboxCount;
        if (totalOutbox > 0)
        {
            PosOutboxBadge.Value = totalOutbox;
            PosOutboxBadge.Visibility = Visibility.Visible;
            SyncOutboxMenuItem.Text = $"Sync offline orders ({store.PendingOutboxCount})";
        }
        else
        {
            PosOutboxBadge.Visibility = Visibility.Collapsed;
            SyncOutboxMenuItem.Text = "Sync offline orders";
        }

        // Show native InfoBar for subscription read-only, offline mode, pending outbox, or failed sync review
        if (store.IsSubscriptionReadOnly)
        {
            ConnectivityBar.Severity = InfoBarSeverity.Error;
            ConnectivityBar.Title = "Workspace read-only";
            ConnectivityBar.Message = $"Subscription status is {tenant?.Status}. Contact billing to resume mutations.";
            ConnectivityActionBtn.Content = "Refresh";
            ConnectivityBar.IsOpen = true;
        }
        else if (!store.IsOnline)
        {
            ConnectivityBar.Severity = InfoBarSeverity.Warning;
            ConnectivityBar.Title = "Working offline";
            ConnectivityBar.Message = store.PendingOutboxCount > 0
                ? $"Using local SQLite cache · {store.PendingOutboxCount} POS order(s) queued for sync."
                : "Using local SQLite cache until connection to StackLyra API is restored.";
            ConnectivityActionBtn.Content = store.PendingOutboxCount > 0 ? "Sync now" : "Reconnect";
            ConnectivityBar.IsOpen = true;
        }
        else if (store.FailedOutboxCount > 0)
        {
            ConnectivityBar.Severity = InfoBarSeverity.Warning;
            ConnectivityBar.Title = "Failed offline sync requires review";
            ConnectivityBar.Message = $"{store.FailedOutboxCount} queued order(s) were rejected by the server. Open Settings → Offline SQLite outbox to inspect or discard.";
            ConnectivityActionBtn.Content = "Open Settings";
            ConnectivityBar.IsOpen = true;
        }
        else if (store.PendingOutboxCount > 0)
        {
            ConnectivityBar.Severity = InfoBarSeverity.Informational;
            ConnectivityBar.Title = "Offline orders ready to sync";
            ConnectivityBar.Message = $"{store.PendingOutboxCount} queued order(s) waiting to replay idempotently to Supabase.";
            ConnectivityActionBtn.Content = "Sync now";
            ConnectivityBar.IsOpen = true;
        }
        else
        {
            ConnectivityBar.IsOpen = false;
        }
    }

    private void OnNavSelectionChanged(NavigationView sender, NavigationViewSelectionChangedEventArgs args)
    {
        if (args.IsSettingsSelected)
        {
            NavigateByTag("settings");
            return;
        }

        if (args.SelectedItem is NavigationViewItem item && item.Tag is string tag)
        {
            NavigateByTag(tag);
        }
    }

    private void NavigateByTag(string tag)
    {
        Type target = tag switch
        {
            "dashboard" => typeof(DashboardPage),
            "pos" => typeof(PosTerminalPage),
            "sales" => typeof(SalesOrdersPage),
            "purchasing" => typeof(PurchasingPage),
            "inventory" => typeof(InventoryPage),
            "invoices" => typeof(InvoicesPage),
            "accounting" => typeof(AccountingPage),
            "hr" => typeof(PeopleHrPage),
            "reports" => typeof(ReportsPage),
            "settings" => typeof(SettingsPage),
            _ => typeof(DashboardPage)
        };

        if (ContentFrame.CurrentSourcePageType != target)
            ContentFrame.Navigate(target);
    }

    private void OnGlobalSearchTextChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        if (args.Reason != AutoSuggestionBoxTextChangeReason.UserInput) return;
        var q = sender.Text?.Trim() ?? "";
        var store = AppSessionStore.Current;

        sender.ItemsSource = _navCatalog
            .Where(item => item.Permission == null || store.HasPermission(item.Permission))
            .Where(item => string.IsNullOrWhiteSpace(q) || item.Label.Contains(q, StringComparison.OrdinalIgnoreCase))
            .Select(item => item.Label)
            .ToList();
    }

    private void OnGlobalSearchChosen(AutoSuggestBox sender, AutoSuggestBoxSuggestionChosenEventArgs args)
    {
        if (args.SelectedItem is string label)
            JumpToModule(label);
    }

    private void OnGlobalSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var query = args.ChosenSuggestion as string ?? args.QueryText;
        if (!string.IsNullOrWhiteSpace(query))
            JumpToModule(query);
    }

    private void JumpToModule(string query)
    {
        var match = _navCatalog.FirstOrDefault(x => x.Label.Contains(query, StringComparison.OrdinalIgnoreCase));
        if (string.IsNullOrEmpty(match.Tag)) return;

        if (match.Tag == "settings")
        {
            NavView.SelectedItem = NavView.SettingsItem;
        }
        else
        {
            var navItem = NavView.MenuItems.OfType<NavigationViewItem>().FirstOrDefault(i => (string?)i.Tag == match.Tag);
            if (navItem != null) NavView.SelectedItem = navItem;
        }
        GlobalSearchBox.Text = "";
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
        => await AppSessionStore.Current.RefreshWorkspaceAsync();

    private async void OnConnectivityActionClick(object sender, RoutedEventArgs e)
    {
        var store = AppSessionStore.Current;
        if (store.FailedOutboxCount > 0 && store.IsOnline && !store.IsSubscriptionReadOnly)
        {
            NavView.SelectedItem = NavView.SettingsItem;
        }
        else if (store.PendingOutboxCount > 0)
        {
            OnSyncOutboxClick(sender, e);
        }
        else
        {
            await store.RefreshWorkspaceAsync();
        }
    }

    private async void OnSyncOutboxClick(object sender, RoutedEventArgs e)
    {
        var (synced, retrying, failed) = await AppSessionStore.Current.SyncOfflineOutboxAsync();
        await new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Offline sync complete",
            Content = $"Synced: {synced} order(s)\nRetrying (network): {retrying}\nRejected (review in Settings): {failed}",
            CloseButtonText = "OK"
        }.ShowAsync();
    }

    private void OnThemeSystemClick(object sender, RoutedEventArgs e) => MainWindow.Instance?.ApplyTheme(ElementTheme.Default);
    private void OnThemeLightClick(object sender, RoutedEventArgs e) => MainWindow.Instance?.ApplyTheme(ElementTheme.Light);
    private void OnThemeDarkClick(object sender, RoutedEventArgs e) => MainWindow.Instance?.ApplyTheme(ElementTheme.Dark);

    private async void OnSignOutClick(object sender, RoutedEventArgs e)
    {
        await AppSessionStore.Current.SignOutAsync();
        MainWindow.Instance?.NavigateToSignIn();
    }
}
