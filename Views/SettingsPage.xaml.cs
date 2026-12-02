using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class SettingsPage : Page
{
    private bool _initializing;

    public SettingsPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStateChanged;
        BindData();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged() => DispatcherQueue.TryEnqueue(BindData);

    private void BindData()
    {
        _initializing = true;
        var store = AppSessionStore.Current;
        SqlitePathText.Text = store.OfflineStore.DatabasePath;

        ThemeCombo.SelectedIndex = store.SavedTheme switch
        {
            ElementTheme.Light => 1,
            ElementTheme.Dark => 2,
            _ => 0
        };

        var pra = store.State?.PraConfig;
        BrandNameBox.Text = store.Tenant?.DisplayTitle ?? "";
        CashTaxBox.Value = pra?.CashTaxRate ?? 16;
        CardTaxBox.Value = pra?.CardTaxRate ?? 5;
        RetailTaxBox.Value = pra?.RetailTaxRate ?? 18;
        ServiceChargeBox.Value = pra?.ServiceChargePercent ?? 0;

        bool canManagePra = store.HasPermission("settings:pra:manage");
        bool canAdjustFloor = store.HasPermission("inventory:adjust");
        WorkspaceSectionLabel.Visibility = (canManagePra || canAdjustFloor) ? Visibility.Visible : Visibility.Collapsed;
        PraSettingsCard.Visibility = canManagePra ? Visibility.Visible : Visibility.Collapsed;
        FloorSettingsCard.Visibility = canAdjustFloor ? Visibility.Visible : Visibility.Collapsed;

        RenderOutbox();
        RenderFloorSettings();
        _initializing = false;
    }

    private void OnThemeSelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_initializing || ThemeCombo.SelectedItem is not ComboBoxItem item) return;
        var theme = item.Tag?.ToString() switch
        {
            "Light" => ElementTheme.Light,
            "Dark" => ElementTheme.Dark,
            _ => ElementTheme.Default
        };
        MainWindow.Instance?.ApplyTheme(theme);
    }

    private void RenderOutbox()
    {
        OutboxPanel.Children.Clear();
        var tid = AppSessionStore.Current.Tenant?.Id;
        var secondary = ThemeHelper.TextSecondary(this);
        if (string.IsNullOrWhiteSpace(tid)) return;

        var items = AppSessionStore.Current.OfflineStore.ListPendingOrders(tid);
        if (items.Count == 0)
        {
            OutboxPanel.Children.Add(new TextBlock { Text = "No pending offline orders. All POS sales are synced.", Foreground = secondary });
            return;
        }

        foreach (var item in items)
        {
            var g = new Grid { ColumnSpacing = 8 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = $"{item.Summary} · {item.TotalLabel} ({item.Status})", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            info.Children.Add(new TextBlock { Text = $"Key: {item.IdempotencyKey}  {item.LastError}", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(info, 0);

            var delBtn = new Button { Content = "Discard" };
            delBtn.Click += (_, _) =>
            {
                AppSessionStore.Current.OfflineStore.DeleteQueuedOrder(item.RowId);
                AppSessionStore.Current.UpdateOutboxCount();
                AppSessionStore.Current.NotifyChanged();
                RenderOutbox();
            };
            Grid.SetColumn(delBtn, 1);

            g.Children.Add(info);
            g.Children.Add(delBtn);
            OutboxPanel.Children.Add(g);
        }
    }

    private void RenderFloorSettings()
    {
        var tables = AppSessionStore.Current.State?.RestaurantTables ?? new();
        var servers = AppSessionStore.Current.State?.Servers ?? new();
        FloorSummaryText.Text = $"{tables.Count} table(s) · {servers.Count} server(s)";

        var secondary = ThemeHelper.TextSecondary(this);
        TablesListPanel.Children.Clear();
        if (tables.Count == 0)
            TablesListPanel.Children.Add(new TextBlock { Text = "No tables configured.", Foreground = secondary, FontSize = 12 });
        else
            foreach (var t in tables)
            {
                var g = new Grid { ColumnSpacing = 6 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(new TextBlock { Text = t, VerticalAlignment = VerticalAlignment.Center });
                var rem = new Button { Content = "Remove", Padding = new Thickness(8, 2, 8, 2) };
                rem.Click += async (_, _) => await UpdateFloorAsync(new { removeTable = t });
                Grid.SetColumn(rem, 1);
                g.Children.Add(rem);
                TablesListPanel.Children.Add(g);
            }

        ServersListPanel.Children.Clear();
        if (servers.Count == 0)
            ServersListPanel.Children.Add(new TextBlock { Text = "No servers configured.", Foreground = secondary, FontSize = 12 });
        else
            foreach (var s in servers)
            {
                var g = new Grid { ColumnSpacing = 6 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
                g.Children.Add(new TextBlock { Text = s, VerticalAlignment = VerticalAlignment.Center });
                var rem = new Button { Content = "Remove", Padding = new Thickness(8, 2, 8, 2) };
                rem.Click += async (_, _) => await UpdateFloorAsync(new { removeServer = s });
                Grid.SetColumn(rem, 1);
                g.Children.Add(rem);
                ServersListPanel.Children.Add(g);
            }
    }

    private async Task UpdateFloorAsync(object payload)
    {
        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(payload);
            AppSessionStore.Current.ApplyUpdatedState(updated);
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Update failed", ex.Message);
        }
    }

    private async void OnAddTableClick(object sender, RoutedEventArgs e)
    {
        var name = NewTableBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        NewTableBox.Text = "";
        await UpdateFloorAsync(new { addTable = name });
    }

    private async void OnAddServerClick(object sender, RoutedEventArgs e)
    {
        var name = NewServerBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(name)) return;
        NewServerBox.Text = "";
        await UpdateFloorAsync(new { addServer = name });
    }

    private async void OnSavePraClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new
            {
                branding = new { displayName = BrandNameBox.Text.Trim() },
                praConfig = new
                {
                    cashTaxRate = double.IsNaN(CashTaxBox.Value) ? 16 : CashTaxBox.Value,
                    cardTaxRate = double.IsNaN(CardTaxBox.Value) ? 5 : CardTaxBox.Value,
                    retailTaxRate = double.IsNaN(RetailTaxBox.Value) ? 18 : RetailTaxBox.Value,
                    serviceChargePercent = double.IsNaN(ServiceChargeBox.Value) ? 0 : ServiceChargeBox.Value
                }
            });
            AppSessionStore.Current.ApplyUpdatedState(updated);
            ShowStatus(InfoBarSeverity.Success, "Saved", "PRA tax rates and branding updated across Web and Windows.");
        }
        catch (Exception ex)
        {
            ShowStatus(InfoBarSeverity.Error, "Update failed", ex.Message);
        }
    }

    private async void OnSyncOutboxClick(object sender, RoutedEventArgs e)
    {
        var (synced, failed) = await AppSessionStore.Current.SyncOfflineOutboxAsync();
        RenderOutbox();
        ShowStatus(
            failed == 0 ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
            "Outbox sync complete",
            $"Synced {synced} order(s); {failed} remaining.");
    }

    private void ShowStatus(InfoBarSeverity sev, string title, string message)
    {
        StatusBar.Severity = sev;
        StatusBar.Title = title;
        StatusBar.Message = message;
        StatusBar.IsOpen = true;
    }
}
