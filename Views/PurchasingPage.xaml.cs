using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class PurchasingPage : Page
{
    private PurchasingView? _view;

    public PurchasingPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void OnSectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (PoContainer == null) return;
        var tag = sender.SelectedItem?.Tag?.ToString() ?? "po";
        PoContainer.Visibility = tag == "po" ? Visibility.Visible : Visibility.Collapsed;
        GrnContainer.Visibility = tag == "grn" ? Visibility.Visible : Visibility.Collapsed;
        SuppliersContainer.Visibility = tag == "suppliers" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task LoadAsync()
    {
        try
        {
            _view = await AppSessionStore.Current.Api.GetPurchasingAsync();
            RenderView();
        }
        catch (Exception ex)
        {
            PoPanel.Children.Clear();
            PoPanel.Children.Add(new TextBlock { Text = $"Unable to load purchasing data: {ex.Message}", TextWrapping = TextWrapping.Wrap });
        }
    }

    private void RenderView()
    {
        if (_view == null) return;
        var subtle = ThemeHelper.SubtleBg(this);
        var secondary = ThemeHelper.TextSecondary(this);

        PoPanel.Children.Clear();
        if (_view.PurchaseOrders.Count == 0)
            PoPanel.Children.Add(new TextBlock { Text = "No purchase orders yet.", Foreground = secondary });
        else
            foreach (var po in _view.PurchaseOrders)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid { ColumnSpacing = 12 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = $"{po.PoNumber} · {po.SupplierName}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                left.Children.Add(new TextBlock { Text = $"{po.ShortDate} · {po.Lines.Count} line(s) · {po.Status}", FontSize = 11, Foreground = secondary });
                Grid.SetColumn(left, 0);

                var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, VerticalAlignment = VerticalAlignment.Center };
                right.Children.Add(new TextBlock { Text = po.TotalLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });

                if (po.Status == "DRAFT")
                {
                    var placeBtn = new Button { Content = "Place order" };
                    placeBtn.Click += async (_, _) =>
                    {
                        placeBtn.IsEnabled = false;
                        try
                        {
                            _view = await AppSessionStore.Current.Api.PostPurchasingAsync(new { action = "PLACE_ORDER", poId = po.Id });
                            RenderView();
                        }
                        catch (Exception ex)
                        {
                            placeBtn.IsEnabled = true;
                            await new ContentDialog { XamlRoot = XamlRoot, Title = "Place order failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                        }
                    };
                    right.Children.Add(placeBtn);
                }
                Grid.SetColumn(right, 1);

                g.Children.Add(left);
                g.Children.Add(right);
                card.Child = g;
                PoPanel.Children.Add(card);
            }

        GrnPanel.Children.Clear();
        if (_view.GoodsReceipts.Count == 0)
            GrnPanel.Children.Add(new TextBlock { Text = "No goods receipts recorded yet.", Foreground = secondary });
        else
            foreach (var grn in _view.GoodsReceipts)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = $"{grn.GrnNumber} (PO: {grn.PoNumber}) · {grn.SupplierName}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                left.Children.Add(new TextBlock { Text = $"Received by {grn.ReceivedBy}", FontSize = 11, Foreground = secondary });
                Grid.SetColumn(left, 0);

                var amt = new TextBlock { Text = grn.TotalLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(amt, 1);

                g.Children.Add(left);
                g.Children.Add(amt);
                card.Child = g;
                GrnPanel.Children.Add(card);
            }

        SuppliersPanel.Children.Clear();
        if (_view.Suppliers.Count == 0)
            SuppliersPanel.Children.Add(new TextBlock { Text = "No suppliers added yet.", Foreground = secondary });
        else
            foreach (var sup in _view.Suppliers)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = sup.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                left.Children.Add(new TextBlock { Text = $"{sup.Phone}  {sup.NtnOrCnic}", FontSize = 11, Foreground = secondary });
                Grid.SetColumn(left, 0);

                var bal = new TextBlock { Text = sup.BalanceLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(bal, 1);

                g.Children.Add(left);
                g.Children.Add(bal);
                card.Child = g;
                SuppliersPanel.Children.Add(card);
            }
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e) => await LoadAsync();

    private async void OnAddSupplierClick(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { Header = "Supplier name", PlaceholderText = "e.g. Lahore Wholesale Foods" };
        var phoneBox = new TextBox { Header = "Phone", PlaceholderText = "0300-1234567" };
        var ntnBox = new TextBox { Header = "NTN / CNIC (optional)" };
        var panel = new StackPanel { Spacing = 10, MinWidth = 340 };
        panel.Children.Add(nameBox);
        panel.Children.Add(phoneBox);
        panel.Children.Add(ntnBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "New supplier",
            Content = panel,
            PrimaryButtonText = "Create",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(nameBox.Text)) return;

        try
        {
            _view = await AppSessionStore.Current.Api.PostPurchasingAsync(new
            {
                action = "CREATE_SUPPLIER",
                name = nameBox.Text.Trim(),
                phone = phoneBox.Text.Trim(),
                ntnOrCnic = ntnBox.Text.Trim()
            });
            RenderView();
        }
        catch (Exception ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Error", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
        }
    }
}
