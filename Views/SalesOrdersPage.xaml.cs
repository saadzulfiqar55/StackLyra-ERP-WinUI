using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class SalesOrdersPage : Page
{
    private readonly List<Order> _loadedOrders = new();
    private string? _nextCursor;
    private string _statusFilter = "ALL";
    private bool _loaded;

    public SalesOrdersPage()
    {
        InitializeComponent();
        Loaded += async (_, _) =>
        {
            _loaded = true;
            ExportCsvBtn.Visibility = AppSessionStore.Current.HasPermission("pos:discount:override")
                ? Visibility.Visible
                : Visibility.Collapsed;
            await LoadOrdersAsync(reset: true);
        };
    }

    private string? ResolveFromIso()
    {
        var tag = (DateRangeBox.SelectedItem as ComboBoxItem)?.Tag?.ToString() ?? "ALL";
        var now = DateTime.Now;
        return tag switch
        {
            "TODAY" => new DateTimeOffset(new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Local)).ToUniversalTime().ToString("O"),
            "7D" => new DateTimeOffset(new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Local).AddDays(-6)).ToUniversalTime().ToString("O"),
            "30D" => new DateTimeOffset(new DateTime(now.Year, now.Month, now.Day, 0, 0, 0, DateTimeKind.Local).AddDays(-29)).ToUniversalTime().ToString("O"),
            _ => null
        };
    }

    private async Task LoadOrdersAsync(bool reset)
    {
        if (reset)
        {
            _loadedOrders.Clear();
            _nextCursor = null;
        }

        try
        {
            var page = await AppSessionStore.Current.Api.GetOrdersPageAsync(
                cursor: _nextCursor,
                limit: 50,
                search: SearchBox.Text?.Trim(),
                fromIso: ResolveFromIso());

            _loadedOrders.AddRange(page.Items);
            _nextCursor = page.NextCursor;
        }
        catch
        {
            if (reset && AppSessionStore.Current.State?.Orders != null)
                _loadedOrders.AddRange(AppSessionStore.Current.State.Orders);
        }

        ApplyLocalStatusFilter();
    }

    private void ApplyLocalStatusFilter()
    {
        var filtered = _statusFilter switch
        {
            "CONFIRMED" => _loadedOrders.Where(o => !o.Voided).ToList(),
            "VOIDED" => _loadedOrders.Where(o => o.Voided).ToList(),
            "PRA_PENDING" => _loadedOrders.Where(o => !o.Voided && o.PraSyncStatus is "PENDING_OFFLINE" or "FAILED").ToList(),
            _ => _loadedOrders.ToList()
        };

        OrdersList.ItemsSource = null;
        OrdersList.ItemsSource = filtered;
        CountText.Text = $"Showing {filtered.Count} of {_loadedOrders.Count} loaded order(s)";
        LoadMoreBtn.Visibility = string.IsNullOrWhiteSpace(_nextCursor) ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await LoadOrdersAsync(true);
    private async void OnLoadMoreClick(object sender, RoutedEventArgs e) => await LoadOrdersAsync(false);
    private async void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => await LoadOrdersAsync(true);

    private async void OnDateRangeChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_loaded) await LoadOrdersAsync(true);
    }

    private void OnStatusFilterChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        _statusFilter = sender.SelectedItem?.Tag?.ToString() ?? "ALL";
        if (_loaded) ApplyLocalStatusFilter();
    }

    private async void OnExportCsvClick(object sender, RoutedEventArgs e)
    {
        ExportCsvBtn.IsEnabled = false;
        try
        {
            var csv = await AppSessionStore.Current.Api.ExportOrdersCsvAsync(fromIso: ResolveFromIso());
            var dir = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            var downloads = Path.Combine(dir, "Downloads");
            if (!Directory.Exists(downloads)) downloads = Environment.GetFolderPath(Environment.SpecialFolder.Desktop);
            var file = Path.Combine(downloads, $"StackLyra_PRA_Sales_Tax_Register_{DateTime.Now:yyyyMMdd_HHmmss}.csv");
            await File.WriteAllTextAsync(file, csv);
            ShowInfo(InfoBarSeverity.Success, "PRA CSV exported", $"Saved to {file}");
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "Export failed", ex.Message);
        }
        finally
        {
            ExportCsvBtn.IsEnabled = true;
        }
    }

    private async void OnOrderClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not Order order) return;
        var text = ThermalReceiptService.FormatReceiptText(
            order, AppSessionStore.Current.Tenant, AppSessionStore.Current.State?.PraConfig);

        var canVoid = AppSessionStore.Current.HasPermission("pos:sale:void") && !order.Voided;
        var canRetryPra = !order.Voided && order.PraSyncStatus is "PENDING_OFFLINE" or "FAILED";

        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(new ScrollViewer
        {
            MaxHeight = 380,
            Content = new TextBox
            {
                Text = text,
                IsReadOnly = true,
                AcceptsReturn = true,
                FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas, Courier New"),
                FontSize = 12,
                MinWidth = 420
            }
        });

        var actionsRow = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8 };
        var exportBtn = new Button { Content = "Export ESC/POS raw" };
        exportBtn.Click += (_, _) =>
        {
            var path = ThermalReceiptService.ExportEscPosToSpoolFile(order, text);
            ShowInfo(InfoBarSeverity.Success, "ESC/POS exported", path);
        };
        actionsRow.Children.Add(exportBtn);

        ContentDialog? dialog = null;

        if (canRetryPra)
        {
            var retryBtn = new Button { Content = "Retry PRA / FBR sync" };
            retryBtn.Click += async (_, _) =>
            {
                retryBtn.IsEnabled = false;
                try
                {
                    var res = await AppSessionStore.Current.Api.RetryPraCloudAsync(order.Id);
                    dialog?.Hide();
                    ShowInfo(
                        res.Order?.PraSyncStatus == "SYNCED" ? InfoBarSeverity.Success : InfoBarSeverity.Warning,
                        "Fiscal sync updated",
                        res.Order?.PraSyncStatus == "SYNCED"
                            ? $"Fiscalized! Official # {res.Order.PraInvoiceNumber}"
                            : $"Status: {res.Order?.PraSyncStatus ?? "Pending"}");
                    await LoadOrdersAsync(true);
                }
                catch (Exception ex)
                {
                    retryBtn.IsEnabled = true;
                    ShowInfo(InfoBarSeverity.Error, "PRA retry failed", ex.Message);
                }
            };
            actionsRow.Children.Add(retryBtn);
        }

        if (canVoid)
        {
            var voidBtn = new Button { Content = "Void / Refund order" };
            voidBtn.Click += async (_, _) =>
            {
                dialog?.Hide();
                await PromptVoidOrderAsync(order);
            };
            actionsRow.Children.Add(voidBtn);
        }

        panel.Children.Add(actionsRow);

        dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = order.Voided ? $"Order {order.InvoiceNumber} (VOIDED)" : $"Order {order.InvoiceNumber}",
            Content = panel,
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close
        };
        await dialog.ShowAsync();
    }

    private async Task PromptVoidOrderAsync(Order order)
    {
        var reasonBox = new TextBox
        {
            Header = $"Void & issue Credit Note for {order.InvoiceNumber} ({order.GrandTotalLabel})",
            PlaceholderText = "Reason for void / refund (e.g. customer cancelled)"
        };
        var confirm = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Void POS order",
            Content = reasonBox,
            PrimaryButtonText = "Void & reverse ledger",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Close
        };

        if (await confirm.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var res = await AppSessionStore.Current.Api.VoidOrderAsync(order.Id, reasonBox.Text.Trim());
            if (string.Equals(res.FiscalMode, "LOCAL_IMS", StringComparison.OrdinalIgnoreCase) &&
                res.CreditNotePraPayload.HasValue)
            {
                await LocalImsBridgeService.DispatchToLocalImsAsync(res.CreditNotePraPayload.Value, res.LocalImsUrl);
            }
            if (res.Db != null) AppSessionStore.Current.ApplyUpdatedState(res.Db);
            ShowInfo(InfoBarSeverity.Success, "Order voided", $"Issued Credit Note {res.CreditNoteNumber ?? "CN"}. Stock, Khata & GL reversed.");
            await LoadOrdersAsync(true);
        }
        catch (Exception ex)
        {
            ShowInfo(InfoBarSeverity.Error, "Void failed", ex.Message);
        }
    }

    private void ShowInfo(InfoBarSeverity sev, string title, string message)
    {
        SalesInfoBar.Severity = sev;
        SalesInfoBar.Title = title;
        SalesInfoBar.Message = message;
        SalesInfoBar.IsOpen = true;
    }
}
