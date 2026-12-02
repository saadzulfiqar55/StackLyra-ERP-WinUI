using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class InventoryPage : Page
{
    public InventoryPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStateChanged;
        RenderAll();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged() => DispatcherQueue.TryEnqueue(RenderAll);
    private void OnFilterChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args) => RenderProducts();

    private void OnViewSelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (CatalogContainer == null || MaterialsContainer == null) return;
        bool isCatalog = sender.SelectedItem?.Tag?.ToString() != "materials";
        CatalogContainer.Visibility = isCatalog ? Visibility.Visible : Visibility.Collapsed;
        MaterialsContainer.Visibility = isCatalog ? Visibility.Collapsed : Visibility.Visible;
        ProductSearchBox.Visibility = isCatalog ? Visibility.Visible : Visibility.Collapsed;
    }

    private void RenderAll()
    {
        bool canAdjust = AppSessionStore.Current.HasPermission("inventory:adjust");
        AddProductBtn.Visibility = canAdjust ? Visibility.Visible : Visibility.Collapsed;
        AddMaterialBtn.Visibility = canAdjust ? Visibility.Visible : Visibility.Collapsed;
        RenderProducts();
        RenderMaterials();
    }

    private void RenderProducts()
    {
        ProductsPanel.Children.Clear();
        var products = AppSessionStore.Current.State?.Products ?? new();
        var q = ProductSearchBox.Text?.Trim() ?? "";
        var secondary = ThemeHelper.TextSecondary(this);

        var filtered = products.Where(p =>
            string.IsNullOrWhiteSpace(q) ||
            p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            p.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
            p.Category.Contains(q, StringComparison.OrdinalIgnoreCase)).ToList();

        if (filtered.Count == 0)
        {
            ProductsPanel.Children.Add(new TextBlock { Text = "No products match the filter.", Foreground = secondary, Margin = new Thickness(8, 12, 8, 12) });
            return;
        }

        bool canArchive = AppSessionStore.Current.HasPermission("inventory:archive");
        foreach (var p in filtered)
        {
            var g = new Grid { ColumnSpacing = 12, Padding = new Thickness(8, 8, 8, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = $"{p.Name} ({p.Code})", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 13 });
            left.Children.Add(new TextBlock { Text = $"{p.Category} · {p.Segment} · Tax: {p.TaxMode} · {p.Variants.Count} variant(s)", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(left, 0);

            var price = new TextBlock { Text = p.PriceLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(price, 1);

            var stock = new TextBlock { Text = p.StockLabel, Foreground = secondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(stock, 2);

            g.Children.Add(left);
            g.Children.Add(price);
            g.Children.Add(stock);

            if (canArchive)
            {
                var archBtn = new Button { Content = "Archive", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                archBtn.Click += async (_, _) =>
                {
                    archBtn.IsEnabled = false;
                    try
                    {
                        var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { deleteProductId = p.Id });
                        AppSessionStore.Current.ApplyUpdatedState(updated);
                    }
                    catch (Exception ex)
                    {
                        archBtn.IsEnabled = true;
                        await new ContentDialog { XamlRoot = XamlRoot, Title = "Archive failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                    }
                };
                Grid.SetColumn(archBtn, 3);
                g.Children.Add(archBtn);
            }

            ProductsPanel.Children.Add(g);
        }
    }

    private void RenderMaterials()
    {
        MaterialsPanel.Children.Clear();
        var items = AppSessionStore.Current.State?.StockMonitor ?? new();
        var secondary = ThemeHelper.TextSecondary(this);

        if (items.Count == 0)
        {
            MaterialsPanel.Children.Add(new TextBlock { Text = "No material stock items configured.", Foreground = secondary });
            return;
        }

        bool canAdjust = AppSessionStore.Current.HasPermission("inventory:adjust");
        foreach (var item in items)
        {
            var card = new Border
            {
                Background = ThemeHelper.SubtleBg(this),
                CornerRadius = new CornerRadius(6),
                Padding = new Thickness(12, 10, 12, 10)
            };
            var g = new Grid { ColumnSpacing = 12 };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel { Spacing = 4 };
            left.Children.Add(new TextBlock { Text = $"{item.Name} ({item.Sku}) — {item.QtyLabel}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            left.Children.Add(new ProgressBar { Value = item.Percent, Maximum = 100 });
            Grid.SetColumn(left, 0);

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 6, VerticalAlignment = VerticalAlignment.Center };
            if (canAdjust)
            {
                var minus = new Button { Content = "-1" };
                minus.Click += async (_, _) => await AdjustMaterialAsync(item.Id, -1);
                var plus = new Button { Content = "+5" };
                plus.Click += async (_, _) => await AdjustMaterialAsync(item.Id, 5);
                var restock = new Button { Content = "Fill target" };
                restock.Click += async (_, _) =>
                {
                    restock.IsEnabled = false;
                    try
                    {
                        var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { reorderStockId = item.Id });
                        AppSessionStore.Current.ApplyUpdatedState(updated);
                    }
                    catch (Exception ex)
                    {
                        restock.IsEnabled = true;
                        await new ContentDialog { XamlRoot = XamlRoot, Title = "Restock failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                    }
                };
                right.Children.Add(minus);
                right.Children.Add(plus);
                right.Children.Add(restock);
            }
            Grid.SetColumn(right, 1);

            g.Children.Add(left);
            g.Children.Add(right);
            card.Child = g;
            MaterialsPanel.Children.Add(card);
        }
    }

    private async Task AdjustMaterialAsync(string stockId, double delta)
    {
        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { adjustStockQty = new { stockId, delta } });
            AppSessionStore.Current.ApplyUpdatedState(updated);
        }
        catch (Exception ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Stock adjustment failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
        }
    }

    private async void OnAddProductClick(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { Header = "Product name", PlaceholderText = "e.g. Chicken Karahi" };
        var codeBox = new TextBox { Header = "SKU / Code", PlaceholderText = "e.g. KAR-01" };
        var catBox = new TextBox { Header = "Category", Text = "Main Course" };
        var priceBox = new NumberBox { Header = "Selling price (PKR)", Value = 500, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var costBox = new NumberBox { Header = "Cost price (PKR)", Value = 300, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var stockBox = new NumberBox { Header = "Opening stock", Value = 25, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };

        var panel = new StackPanel { Spacing = 10, MinWidth = 360 };
        panel.Children.Add(nameBox);
        panel.Children.Add(codeBox);
        panel.Children.Add(catBox);
        panel.Children.Add(priceBox);
        panel.Children.Add(costBox);
        panel.Children.Add(stockBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "New catalog product",
            Content = panel,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(nameBox.Text)) return;

        var id = $"prod-{Guid.NewGuid():N}"[..16];
        var newProd = new
        {
            id,
            code = string.IsNullOrWhiteSpace(codeBox.Text) ? $"SKU-{DateTime.Now:HHmmss}" : codeBox.Text.Trim(),
            name = nameBox.Text.Trim(),
            nameUrdu = "",
            segment = "RESTAURANT",
            category = string.IsNullOrWhiteSpace(catBox.Text) ? "General" : catBox.Text.Trim(),
            kitchenStation = "KARAHI_HANDI",
            taxMode = "EXCLUSIVE",
            stockQty = (int)(double.IsNaN(stockBox.Value) ? 0 : stockBox.Value),
            unit = "Portion",
            variants = new[]
            {
                new
                {
                    id = $"var-{Guid.NewGuid():N}"[..12],
                    name = "Standard",
                    price = double.IsNaN(priceBox.Value) ? 0 : priceBox.Value,
                    costPrice = double.IsNaN(costBox.Value) ? 0 : costBox.Value
                }
            }
        };

        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { newProduct = newProd });
            AppSessionStore.Current.ApplyUpdatedState(updated);
        }
        catch (Exception ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Error", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
        }
    }

    private async void OnAddMaterialClick(object sender, RoutedEventArgs e)
    {
        var nameBox = new TextBox { Header = "Material name", PlaceholderText = "e.g. Basmati Rice" };
        var unitBox = new TextBox { Header = "Unit", Text = "kg" };
        var qtyBox = new NumberBox { Header = "Current quantity", Value = 20, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var targetBox = new NumberBox { Header = "Reorder target", Value = 50, Minimum = 1, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };

        var panel = new StackPanel { Spacing = 10, MinWidth = 340 };
        panel.Children.Add(nameBox);
        panel.Children.Add(unitBox);
        panel.Children.Add(qtyBox);
        panel.Children.Add(targetBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "New material stock item",
            Content = panel,
            PrimaryButtonText = "Save",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(nameBox.Text)) return;

        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new
            {
                addStockItem = new
                {
                    name = nameBox.Text.Trim(),
                    unit = string.IsNullOrWhiteSpace(unitBox.Text) ? "Units" : unitBox.Text.Trim(),
                    currentQty = double.IsNaN(qtyBox.Value) ? 0 : qtyBox.Value,
                    reorderTarget = double.IsNaN(targetBox.Value) ? 10 : targetBox.Value
                }
            });
            AppSessionStore.Current.ApplyUpdatedState(updated);
        }
        catch (Exception ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Error", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
        }
    }
}
