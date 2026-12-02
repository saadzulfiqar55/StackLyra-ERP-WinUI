using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class SalesOrdersPage : Page
{
    private readonly List<Order> _orders = new();
    private string? _nextCursor;

    public SalesOrdersPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadOrdersAsync(reset: true);
    }

    private async Task LoadOrdersAsync(bool reset)
    {
        if (reset)
        {
            _orders.Clear();
            _nextCursor = null;
        }

        try
        {
            var page = await AppSessionStore.Current.Api.GetOrdersPageAsync(
                cursor: _nextCursor,
                limit: 40,
                search: SearchBox.Text?.Trim());

            _orders.AddRange(page.Items);
            _nextCursor = page.NextCursor;
        }
        catch
        {
            if (reset && AppSessionStore.Current.State?.Orders != null)
                _orders.AddRange(AppSessionStore.Current.State.Orders);
        }

        OrdersList.ItemsSource = null;
        OrdersList.ItemsSource = _orders;
        CountText.Text = $"Showing {_orders.Count} order(s)";
        LoadMoreBtn.Visibility = string.IsNullOrWhiteSpace(_nextCursor) ? Visibility.Collapsed : Visibility.Visible;
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await LoadOrdersAsync(true);
    private async void OnLoadMoreClick(object sender, RoutedEventArgs e) => await LoadOrdersAsync(false);
    private async void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args) => await LoadOrdersAsync(true);

    private async void OnOrderClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is not Order order) return;
        var text = ThermalReceiptService.FormatReceiptText(
            order, AppSessionStore.Current.Tenant, AppSessionStore.Current.State?.PraConfig);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = $"Order {order.InvoiceNumber}",
            Content = new ScrollViewer
            {
                MaxHeight = 420,
                Content = new TextBox
                {
                    Text = text,
                    IsReadOnly = true,
                    AcceptsReturn = true,
                    FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas, Courier New"),
                    FontSize = 12,
                    MinWidth = 420
                }
            },
            PrimaryButtonText = "Export ESC/POS raw",
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close
        };
        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
            ThermalReceiptService.ExportEscPosToSpoolFile(order, text);
    }
}
