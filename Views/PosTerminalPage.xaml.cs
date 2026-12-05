using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class PosTerminalPage : Page
{
    private readonly List<CartItem> _cart = new();
    private string _selectedCategory = "All";
    private double _lastComputedTotal;
    private bool _buildingCategories;

    public PosTerminalPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStoreStateChanged;
        BindWorkspaceData();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStoreStateChanged;
    }

    private void OnStoreStateChanged() => DispatcherQueue.TryEnqueue(BindWorkspaceData);

    private async void OnRefreshCatalogClick(object sender, RoutedEventArgs e)
        => await AppSessionStore.Current.RefreshWorkspaceAsync();

    private void BindWorkspaceData()
    {
        var state = AppSessionStore.Current.State;
        if (state == null) return;

        var openShift = state.CashierShifts.FirstOrDefault(s => s.Status == "OPEN");
        if (openShift != null)
        {
            ShiftDetailText.Text = $"Shift open ({openShift.OpenedBy}) · Cash PKR {(openShift.CashSalesMinor / 100.0):N0} · Card PKR {(openShift.CardSalesMinor / 100.0):N0} · Expected PKR {(openShift.ExpectedClosingCashMinor / 100.0):N0}";
            OpenShiftBtn.Visibility = Visibility.Collapsed;
            ReconcileShiftBtn.Visibility = Visibility.Visible;
        }
        else
        {
            ShiftDetailText.Text = "Shift closed · Open a cashier shift to track drawer float and Z-report variance";
            OpenShiftBtn.Visibility = Visibility.Visible;
            ReconcileShiftBtn.Visibility = Visibility.Collapsed;
        }

        DiscountBox.IsEnabled = AppSessionStore.Current.HasPermission("pos:discount:override");

        TableBox.ItemsSource = state.RestaurantTables;
        ServerBox.ItemsSource = state.Servers;
        KhataCustomerBox.ItemsSource = state.Parties.Where(p => p.Type == "CUSTOMER").ToList();
        KhataCustomerBox.DisplayMemberPath = "Name";

        // Native WinUI 3 SelectorBar for categories
        var cats = new List<string> { "All" };
        cats.AddRange(state.Products.Select(p => p.Category).Where(c => !string.IsNullOrWhiteSpace(c)).Distinct().OrderBy(c => c));

        _buildingCategories = true;
        CategorySelector.Items.Clear();
        SelectorBarItem? toSelect = null;
        foreach (var cat in cats)
        {
            var item = new SelectorBarItem { Text = cat, Tag = cat };
            CategorySelector.Items.Add(item);
            if (string.Equals(cat, _selectedCategory, StringComparison.OrdinalIgnoreCase))
                toSelect = item;
        }
        CategorySelector.SelectedItem = toSelect ?? CategorySelector.Items.FirstOrDefault();
        _buildingCategories = false;

        FilterProducts();
        RenderCart();
    }

    private void OnCategorySelectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (_buildingCategories) return;
        _selectedCategory = sender.SelectedItem?.Tag?.ToString() ?? "All";
        FilterProducts();
    }

    private void FilterProducts()
    {
        var products = AppSessionStore.Current.State?.Products ?? new();
        var q = SearchBox.Text?.Trim() ?? "";

        ProductsGrid.ItemsSource = products.Where(p =>
            (_selectedCategory == "All" || string.Equals(p.Category, _selectedCategory, StringComparison.OrdinalIgnoreCase)) &&
            (string.IsNullOrWhiteSpace(q) ||
             p.Name.Contains(q, StringComparison.OrdinalIgnoreCase) ||
             p.Code.Contains(q, StringComparison.OrdinalIgnoreCase) ||
             (p.Barcode?.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false))
        ).ToList();
    }

    private void OnSearchChanged(AutoSuggestBox sender, AutoSuggestBoxTextChangedEventArgs args)
    {
        FilterProducts();
    }

    private async void OnSearchSubmitted(AutoSuggestBox sender, AutoSuggestBoxQuerySubmittedEventArgs args)
    {
        var q = (args.QueryText ?? "").Trim();
        if (string.IsNullOrWhiteSpace(q)) return;

        var products = AppSessionStore.Current.State?.Products ?? new();
        var exact = products.FirstOrDefault(p =>
            string.Equals(p.Barcode, q, StringComparison.OrdinalIgnoreCase) ||
            string.Equals(p.Code, q, StringComparison.OrdinalIgnoreCase));

        if (exact != null)
        {
            await AddProductToCartAsync(exact);
            SearchBox.Text = "";
        }
    }

    private void OnProductCardPointerEntered(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Border card)
        {
            card.Background = ThemeHelper.GetBrush(this, "CardBackgroundFillColorSecondaryBrush", Windows.UI.Color.FromArgb(200, 246, 246, 246));
            card.BorderBrush = ThemeHelper.AccentFill(this);
        }
    }

    private void OnProductCardPointerExited(object sender, Microsoft.UI.Xaml.Input.PointerRoutedEventArgs e)
    {
        if (sender is Border card)
        {
            card.Background = ThemeHelper.CardBg(this);
            card.BorderBrush = ThemeHelper.CardBorder(this);
        }
    }

    private async void OnProductClick(object sender, ItemClickEventArgs e)
    {
        if (e.ClickedItem is Product product)
            await AddProductToCartAsync(product);
    }

    private async Task AddProductToCartAsync(Product product)
    {
        if (product.Variants.Count == 0) return;

        ProductVariant chosen;
        if (product.Variants.Count == 1)
        {
            chosen = product.Variants[0];
        }
        else
        {
            var list = new ListView
            {
                ItemsSource = product.Variants,
                DisplayMemberPath = "DisplayLabel",
                SelectedIndex = 0
            };
            var dialog = new ContentDialog
            {
                XamlRoot = XamlRoot,
                Title = $"Select variant — {product.Name}",
                Content = list,
                PrimaryButtonText = "Add",
                CloseButtonText = "Cancel",
                DefaultButton = ContentDialogButton.Primary
            };
            if (await dialog.ShowAsync() != ContentDialogResult.Primary || list.SelectedItem is not ProductVariant selected)
                return;
            chosen = selected;
        }

        var existing = _cart.FirstOrDefault(c => c.ProductId == product.Id && c.VariantId == chosen.Id);
        if (existing != null)
            existing.Quantity += 1;
        else
            _cart.Add(new CartItem
            {
                CartItemId = Guid.NewGuid().ToString("N"),
                ProductId = product.Id,
                Code = product.Code,
                Name = product.Name,
                NameUrdu = product.NameUrdu,
                Segment = product.Segment,
                KitchenStation = product.KitchenStation,
                VariantId = chosen.Id,
                VariantName = chosen.Name,
                UnitPrice = chosen.Price,
                Quantity = 1,
                TaxMode = product.TaxMode
            });

        RenderCart();
    }

    private void RenderCart()
    {
        CartItemsPanel.Children.Clear();
        int totalQty = _cart.Sum(i => i.Quantity);
        CartCountText.Text = $"{totalQty} item(s)";
        var secondary = ThemeHelper.TextSecondary(this);

        if (_cart.Count == 0)
        {
            CartItemsPanel.Children.Add(new TextBlock
            {
                Text = "Select items from the catalog or scan a barcode to start an order.",
                Foreground = secondary,
                TextWrapping = TextWrapping.Wrap,
                Margin = new Thickness(4, 12, 4, 12)
            });
        }
        else
        {
            var cardBg = ThemeHelper.CardBg(this);
            var cardBorder = ThemeHelper.CardBorder(this);
            foreach (var item in _cart.ToList())
            {
                var row = new Border
                {
                    Background = cardBg,
                    BorderBrush = cardBorder,
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(6),
                    Padding = new Thickness(10, 8, 10, 8)
                };
                var g = new Grid { ColumnSpacing = 8 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var info = new StackPanel();
                info.Children.Add(new TextBlock { Text = item.Name, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 13 });
                info.Children.Add(new TextBlock { Text = $"{item.VariantName} · PKR {item.UnitPrice:N0}", FontSize = 11, Foreground = secondary });
                Grid.SetColumn(info, 0);

                var controls = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 4, VerticalAlignment = VerticalAlignment.Center };
                var minus = new Button { Content = "-", Padding = new Thickness(8, 2, 8, 2) };
                minus.Click += (_, _) =>
                {
                    item.Quantity--;
                    if (item.Quantity <= 0) _cart.Remove(item);
                    RenderCart();
                };
                var qty = new TextBlock { Text = item.Quantity.ToString(), VerticalAlignment = VerticalAlignment.Center, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, MinWidth = 20, TextAlignment = TextAlignment.Center };
                var plus = new Button { Content = "+", Padding = new Thickness(8, 2, 8, 2) };
                plus.Click += (_, _) => { item.Quantity++; RenderCart(); };
                var lineTot = new TextBlock { Text = item.LineTotalLabel, VerticalAlignment = VerticalAlignment.Center, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, Margin = new Thickness(6, 0, 0, 0) };

                controls.Children.Add(minus);
                controls.Children.Add(qty);
                controls.Children.Add(plus);
                controls.Children.Add(lineTot);
                Grid.SetColumn(controls, 1);

                g.Children.Add(info);
                g.Children.Add(controls);
                row.Child = g;
                CartItemsPanel.Children.Add(row);
            }
        }
        RecalculateTotals();
    }

    private void OnCheckoutOptionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (KhataCustomerBox == null || PaymentMethodBox == null) return;
        var pm = GetSelectedText(PaymentMethodBox, "CASH");
        KhataCustomerBox.Visibility = pm == "KHATA_CREDIT" ? Visibility.Visible : Visibility.Collapsed;
        RecalculateTotals();
    }

    private void OnTotalsInputChanged(NumberBox sender, NumberBoxValueChangedEventArgs args) => RecalculateTotals();
    private void OnServiceChargeToggled(object sender, RoutedEventArgs e) => RecalculateTotals();

    private void RecalculateTotals()
    {
        if (SubtotalText == null) return;
        var pra = AppSessionStore.Current.State?.PraConfig ?? new PRAConfig();
        var pm = GetSelectedText(PaymentMethodBox, "CASH");
        double baseRate = pm is "CARD" or "JAZZCASH_EASYPAISA" ? pra.CardTaxRate
            : pm == "SPLIT" ? Math.Round((pra.CashTaxRate + pra.CardTaxRate) / 2.0, 2)
            : pra.CashTaxRate;

        double grossSubtotal = _cart.Sum(i => i.LineTotal);
        double safeDiscount = Math.Min(Math.Max(0, double.IsNaN(DiscountBox.Value) ? 0 : DiscountBox.Value), grossSubtotal);
        double discountRatio = grossSubtotal > 0 ? (grossSubtotal - safeDiscount) / grossSubtotal : 1.0;

        double inclusiveExtracted = 0;
        double exclusiveAdded = 0;
        foreach (var item in _cart)
        {
            if (item.TaxMode == "EXEMPT") continue;
            double lineAfterDiscount = item.LineTotal * discountRatio;
            double itemRate = item.Segment == "RETAIL" ? pra.RetailTaxRate : baseRate;

            if (item.TaxMode == "INCLUSIVE")
            {
                double net = lineAfterDiscount / (1.0 + itemRate / 100.0);
                inclusiveExtracted += lineAfterDiscount - net;
            }
            else
            {
                exclusiveAdded += lineAfterDiscount * (itemRate / 100.0);
            }
        }

        double totalSalesTax = Math.Round(inclusiveExtracted + exclusiveAdded, 0);
        double netAfterDiscount = Math.Round(grossSubtotal - safeDiscount, 0);
        double svc = ServiceChargeToggle.IsOn ? Math.Round(netAfterDiscount * (pra.ServiceChargePercent / 100.0), 0) : 0;
        double posFee = _cart.Count > 0 && (pra.PosServiceFeePkr ?? 0) > 0
            ? Math.Min(100, Math.Round(pra.PosServiceFeePkr!.Value, 0))
            : 0;
        double grand = Math.Round(netAfterDiscount + exclusiveAdded + svc + posFee, 0);
        _lastComputedTotal = grand;

        double tendered = double.IsNaN(CashTenderedBox.Value) ? 0 : Math.Max(0, CashTenderedBox.Value);
        double change = pm == "CASH" ? Math.Max(0, tendered - grand) : 0;

        SubtotalText.Text = $"PKR {Math.Round(grossSubtotal, 0):N0}";
        TaxLabelText.Text = $"{(pra.ResolvedAuthority == "FBR_PAKISTAN" ? "FBR" : "PRA")} sales tax ({baseRate:0.##}%)";
        TaxAmountText.Text = $"PKR {totalSalesTax:N0}";
        PosFeeRow.Visibility = posFee > 0 ? Visibility.Visible : Visibility.Collapsed;
        PosFeeText.Text = $"PKR {posFee:N0}";
        GrandTotalText.Text = $"PKR {grand:N0}";
        ChangeDueText.Text = $"PKR {change:N0}";
    }

    private void OnClearCartClick(object sender, RoutedEventArgs e)
    {
        _cart.Clear();
        DiscountBox.Value = 0;
        CashTenderedBox.Value = 0;
        CustomerNameBox.Text = "";
        CheckoutInfoBar.IsOpen = false;
        RenderCart();
    }

    private async void OnCompleteSaleClick(object sender, RoutedEventArgs e)
    {
        CheckoutInfoBar.IsOpen = false;
        if (_cart.Count == 0)
        {
            ShowCheckoutStatus(InfoBarSeverity.Warning, "Empty ticket", "Add at least one item before checkout.");
            return;
        }

        var pm = GetSelectedText(PaymentMethodBox, "CASH");
        var orderType = GetSelectedText(OrderTypeBox, "DINE_IN");
        var khataParty = KhataCustomerBox.SelectedItem as PartyAccount;

        if (pm == "KHATA_CREDIT" && khataParty == null)
        {
            ShowCheckoutStatus(InfoBarSeverity.Warning, "Select customer", "Choose a Khata customer account for credit billing.");
            return;
        }

        var idempotencyKey = $"winui-pos-{Guid.NewGuid():N}";
        double discount = double.IsNaN(DiscountBox.Value) ? 0 : Math.Max(0, DiscountBox.Value);
        double tendered = double.IsNaN(CashTenderedBox.Value) ? 0 : Math.Max(0, CashTenderedBox.Value);
        if (pm == "CASH" && tendered > 0 && tendered < _lastComputedTotal)
        {
            ShowCheckoutStatus(InfoBarSeverity.Warning, "Insufficient cash tendered", $"Entered PKR {tendered:N0}, but total is PKR {_lastComputedTotal:N0}. Leave 0 for exact cash.");
            return;
        }
        double cashPaid = pm == "CASH" ? (tendered > 0 ? tendered : _lastComputedTotal) : (pm == "SPLIT" ? _lastComputedTotal / 2.0 : 0);
        double cardPaid = pm is "CARD" or "JAZZCASH_EASYPAISA" ? _lastComputedTotal : (pm == "SPLIT" ? _lastComputedTotal / 2.0 : 0);

        var payload = new
        {
            idempotencyKey,
            orderType,
            tableNumber = TableBox.SelectedItem as string,
            waiterName = ServerBox.SelectedItem as string,
            customerName = string.IsNullOrWhiteSpace(CustomerNameBox.Text) ? khataParty?.Name : CustomerNameBox.Text.Trim(),
            khataAccountId = pm == "KHATA_CREDIT" ? khataParty?.Id : null,
            items = _cart.ToList(),
            discountAmount = discount,
            serviceCharge = ServiceChargeToggle.IsOn ? 1 : 0,
            paymentMethod = pm,
            cashPaid,
            cardPaid,
            splitCashRatio = 0.5
        };

        CheckoutBtn.IsEnabled = false;
        try
        {
            var resp = await AppSessionStore.Current.Api.CreateOrderAsync(payload, idempotencyKey);
            var finalOrder = resp.Order;

            // Native Windows Local IMS bridge (albarka-pos v0.9.1 LOCAL_IMS mode -> localhost:8524 -> STAMP_LOCAL)
            if (finalOrder != null &&
                string.Equals(resp.FiscalMode, "LOCAL_IMS", StringComparison.OrdinalIgnoreCase) &&
                resp.PraPayload.HasValue &&
                finalOrder.PraSyncStatus != "SYNCED")
            {
                var imsRes = await LocalImsBridgeService.DispatchToLocalImsAsync(resp.PraPayload.Value, resp.LocalImsUrl);
                if (imsRes.Ok && !string.IsNullOrWhiteSpace(imsRes.InvoiceNumber))
                {
                    try
                    {
                        var stamped = await AppSessionStore.Current.Api.StampLocalImsAsync(
                            finalOrder.Id, imsRes.InvoiceNumber, imsRes.ResponseCode);
                        if (stamped.Order != null) finalOrder = stamped.Order;
                    }
                    catch (Exception stampEx)
                    {
                        ShowCheckoutStatus(InfoBarSeverity.Warning, "Local IMS stamped locally", $"Got {imsRes.InvoiceNumber} from IMS.exe, but stamping to cloud failed: {stampEx.Message}");
                    }
                }
                else
                {
                    ShowCheckoutStatus(InfoBarSeverity.Warning, "Local IMS pending", imsRes.ErrorMessage ?? "Local IMS.exe did not respond; retry later from Sales & Orders.");
                }
            }
            else if (!string.IsNullOrWhiteSpace(resp.PraError))
            {
                ShowCheckoutStatus(InfoBarSeverity.Warning, "Sale saved (fiscal sync pending)", resp.PraError);
            }

            if (resp.Db != null) AppSessionStore.Current.ApplyUpdatedState(resp.Db);
            else await AppSessionStore.Current.RefreshWorkspaceAsync();

            _cart.Clear();
            DiscountBox.Value = 0;
            CashTenderedBox.Value = 0;
            RenderCart();

            if (finalOrder != null)
                await ShowReceiptDialogAsync(finalOrder, isOfflineQueued: false);
        }
        catch (HttpRequestException)
        {
            var tid = AppSessionStore.Current.Tenant?.Id ?? "unknown";
            var uid = AppSessionStore.Current.CurrentUser?.Id ?? "";
            var summary = $"{_cart.Count} item(s) · {pm} · {orderType}";
            AppSessionStore.Current.OfflineStore.EnqueueOfflineOrder(tid, uid, idempotencyKey, payload, summary, _lastComputedTotal);
            AppSessionStore.Current.UpdateOutboxCount();
            AppSessionStore.Current.NotifyChanged();

            var localOrder = new Order
            {
                InvoiceNumber = "OFFLINE-PENDING",
                CreatedAt = DateTimeOffset.Now.ToString("O"),
                OrderType = orderType,
                PaymentMethod = pm,
                Items = _cart.ToList(),
                CashierName = AppSessionStore.Current.CurrentUser?.Name ?? "Cashier",
                PraSyncStatus = "PENDING_OFFLINE",
                TaxBreakdown = new TaxBreakdown { GrandTotal = _lastComputedTotal }
            };

            _cart.Clear();
            RenderCart();
            await ShowReceiptDialogAsync(localOrder, isOfflineQueued: true);
        }
        catch (ApiException ex)
        {
            ShowCheckoutStatus(InfoBarSeverity.Error, "Checkout rejected", ex.Message);
        }
        catch (Exception ex)
        {
            ShowCheckoutStatus(InfoBarSeverity.Error, "Error", ex.Message);
        }
        finally
        {
            CheckoutBtn.IsEnabled = true;
        }
    }

    private async Task ShowReceiptDialogAsync(Order order, bool isOfflineQueued)
    {
        var receiptText = ThermalReceiptService.FormatReceiptText(
            order, AppSessionStore.Current.Tenant, AppSessionStore.Current.State?.PraConfig);
        var kotText = ThermalReceiptService.FormatKotText(order);

        var selector = new SelectorBar();
        selector.Items.Add(new SelectorBarItem { Text = "80mm Receipt", Tag = "receipt" });
        selector.Items.Add(new SelectorBarItem { Text = "Kitchen Ticket (KOT)", Tag = "kot" });
        selector.SelectedItem = selector.Items[0];

        var previewBox = new TextBox
        {
            Text = receiptText,
            IsReadOnly = true,
            AcceptsReturn = true,
            FontFamily = new Microsoft.UI.Xaml.Media.FontFamily("Cascadia Mono, Consolas, Courier New"),
            FontSize = 12,
            MinWidth = 420
        };
        selector.SelectionChanged += (s, _) =>
        {
            previewBox.Text = s.SelectedItem?.Tag?.ToString() == "kot" ? kotText : receiptText;
        };

        var stack = new StackPanel { Spacing = 8 };
        stack.Children.Add(selector);
        stack.Children.Add(new ScrollViewer { MaxHeight = 400, Content = previewBox });

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = isOfflineQueued
                ? "Queued in local SQLite outbox"
                : $"Order fiscalized — {order.InvoiceNumber}",
            Content = stack,
            PrimaryButtonText = "Export ESC/POS raw",
            CloseButtonText = "Close",
            DefaultButton = ContentDialogButton.Close
        };

        if (await dialog.ShowAsync() == ContentDialogResult.Primary)
        {
            var path = ThermalReceiptService.ExportEscPosToSpoolFile(order, receiptText, openCashDrawer: order.PaymentMethod == "CASH");
            ShowCheckoutStatus(InfoBarSeverity.Success, "ESC/POS spool exported", path);
        }
    }

    private async void OnOpenShiftClick(object sender, RoutedEventArgs e)
    {
        var floatBox = new NumberBox { Header = "Opening cash float (PKR)", Value = 5000, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };
        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Open cashier shift",
            Content = floatBox,
            PrimaryButtonText = "Open shift",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new
            {
                openShift = new { openingFloatPkr = double.IsNaN(floatBox.Value) ? 0 : floatBox.Value }
            });
            AppSessionStore.Current.ApplyUpdatedState(updated);
            ShowCheckoutStatus(InfoBarSeverity.Success, "Shift opened", "Cashier register shift is now open.");
        }
        catch (Exception ex)
        {
            ShowCheckoutStatus(InfoBarSeverity.Error, "Open shift failed", ex.Message);
        }
    }

    private async void OnReconcileShiftClick(object sender, RoutedEventArgs e)
    {
        var openShift = AppSessionStore.Current.State?.CashierShifts.FirstOrDefault(s => s.Status == "OPEN");
        if (openShift == null) return;

        var countedBox = new NumberBox
        {
            Header = $"Counted cash (Expected: PKR {(openShift.ExpectedClosingCashMinor / 100.0):N0})",
            Value = openShift.ExpectedClosingCashMinor / 100.0,
            Minimum = 0,
            SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact
        };
        var closeCheck = new CheckBox { Content = "Close shift and finalize Z-Report", IsChecked = true };
        var panel = new StackPanel { Spacing = 10 };
        panel.Children.Add(countedBox);
        panel.Children.Add(closeCheck);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "Reconcile cashier shift",
            Content = panel,
            PrimaryButtonText = "Submit",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary) return;

        try
        {
            var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new
            {
                reconcileShift = new
                {
                    countedCashPkr = double.IsNaN(countedBox.Value) ? 0 : countedBox.Value,
                    close = closeCheck.IsChecked == true
                }
            });
            AppSessionStore.Current.ApplyUpdatedState(updated);
            ShowCheckoutStatus(InfoBarSeverity.Success, "Shift reconciled", "Drawer variance logged to Supabase.");
        }
        catch (Exception ex)
        {
            ShowCheckoutStatus(InfoBarSeverity.Error, "Reconcile failed", ex.Message);
        }
    }

    private static string GetSelectedText(ComboBox box, string fallback)
        => (box.SelectedItem as ComboBoxItem)?.Content?.ToString() ?? fallback;

    private void ShowCheckoutStatus(InfoBarSeverity sev, string title, string message)
    {
        CheckoutInfoBar.Severity = sev;
        CheckoutInfoBar.Title = title;
        CheckoutInfoBar.Message = message;
        CheckoutInfoBar.IsOpen = true;
    }
}
