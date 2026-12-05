using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class DashboardPage : Page
{
    private static readonly string[] MonthNames = ["Jan", "Feb", "Mar", "Apr", "May", "Jun", "Jul", "Aug", "Sep", "Oct", "Nov", "Dec"];

    public DashboardPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStateChanged;
        RenderDashboard();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged() => DispatcherQueue.TryEnqueue(RenderDashboard);

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
        => await AppSessionStore.Current.RefreshWorkspaceAsync();

    private void RenderDashboard()
    {
        var store = AppSessionStore.Current;
        var state = store.State;
        var summary = store.Summary;

        SubtitleText.Text = store.Tenant != null
            ? $"{store.Tenant.DisplayTitle} ({store.Tenant.Slug}) · {store.LastSyncMessage}"
            : "Workspace overview";

        var todayRev = (summary?.Orders?.Ranges?.Today?.RevenueMinor ?? 0) / 100.0;
        var todayCount = summary?.Orders?.Ranges?.Today?.Count ?? 0;
        var monthRev = (summary?.Orders?.Ranges?.Month?.RevenueMinor ?? 0) / 100.0;
        var monthCount = summary?.Orders?.Ranges?.Month?.Count ?? 0;
        var allRev = (summary?.Orders?.RevenueMinor ?? 0) / 100.0;
        var allCount = summary?.Orders?.Count ?? 0;
        var allTax = (summary?.Orders?.TaxMinor ?? 0) / 100.0;

        TodayRevText.Text = $"PKR {todayRev:N0}";
        TodayOrdersText.Text = $"{todayCount} order(s) today";
        MonthRevText.Text = $"PKR {monthRev:N0}";
        MonthOrdersText.Text = $"{monthCount} order(s) this month";
        AllTimeRevText.Text = $"PKR {allRev:N0}";
        TotalTaxText.Text = $"{allCount} orders · PRA tax PKR {allTax:N0}";

        var openShift = state?.CashierShifts?.FirstOrDefault(s => s.Status == "OPEN");
        ShiftStatusText.Text = openShift != null ? "Shift open" : "No open shift";
        CatalogCountText.Text = openShift != null
            ? $"Expected cash PKR {(openShift.ExpectedClosingCashMinor / 100.0):N0}"
            : $"{state?.Products.Count ?? 0} active SKUs · {state?.Parties.Count ?? 0} Khata parties";

        RenderMonthlyChart(summary?.Orders?.MonthlyRevenueMinor ?? new List<long>(), summary?.Year ?? DateTime.Now.Year);
        RenderRecentOrders();
        RenderStockAlerts();
        RenderWaitingTasks();
    }

    private void RenderMonthlyChart(List<long> monthlyMinor, int year)
    {
        ChartTitleText.Text = $"Monthly order revenue ({year})";
        ChartMetaText.Text = "Live SQL summary from Supabase";
        MonthlyChartGrid.Children.Clear();
        MonthlyChartGrid.ColumnDefinitions.Clear();

        long maxMinor = monthlyMinor.Count > 0 ? Math.Max(1, monthlyMinor.Max()) : 1;
        var accent = ThemeHelper.AccentFill(this);
        var secondary = ThemeHelper.TextSecondary(this);
        var subtleBar = ThemeHelper.GetBrush(this, "ControlStrongFillColorDefaultBrush", Windows.UI.Color.FromArgb(110, 128, 128, 128));
        var divider = ThemeHelper.GetBrush(this, "DividerStrokeColorDefaultBrush", Windows.UI.Color.FromArgb(30, 128, 128, 128));

        for (int i = 0; i < 12; i++)
        {
            MonthlyChartGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            long val = i < monthlyMinor.Count ? monthlyMinor[i] : 0;
            double pkr = val / 100.0;
            double ratio = (double)val / maxMinor;
            double barHeight = val > 0 ? Math.Max(10, ratio * 116) : 3;
            bool isCurrentMonth = (i + 1) == DateTime.Now.Month;

            var col = new Grid();
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            col.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star) });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            col.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });

            if (pkr > 0)
            {
                var valLbl = new TextBlock
                {
                    Text = pkr >= 1_000_000 ? $"{pkr / 1_000_000:0.#}M" : (pkr >= 1_000 ? $"{pkr / 1_000:0.#}k" : $"{pkr:0}"),
                    FontSize = 10,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 0, 0, 4),
                    Foreground = secondary
                };
                Grid.SetRow(valLbl, 0);
                col.Children.Add(valLbl);
            }

            var bar = new Border
            {
                Height = barHeight,
                MaxWidth = 42,
                HorizontalAlignment = HorizontalAlignment.Stretch,
                VerticalAlignment = VerticalAlignment.Bottom,
                CornerRadius = new CornerRadius(4, 4, 2, 2),
                Background = isCurrentMonth ? accent : subtleBar,
                Opacity = val > 0 ? (isCurrentMonth ? 1.0 : 0.45) : 0.2
            };
            ToolTipService.SetToolTip(bar, $"{MonthNames[i]} {year}: PKR {pkr:N0}");
            Grid.SetRow(bar, 1);

            var axis = new Border { Height = 1, Background = divider, Margin = new Thickness(0, 0, 0, 4) };
            Grid.SetRow(axis, 2);

            var lbl = new TextBlock
            {
                Text = MonthNames[i],
                FontSize = 11,
                HorizontalAlignment = HorizontalAlignment.Center,
                Foreground = isCurrentMonth ? ThemeHelper.TextPrimary(this) : secondary,
                FontWeight = isCurrentMonth ? Microsoft.UI.Text.FontWeights.SemiBold : Microsoft.UI.Text.FontWeights.Normal
            };
            Grid.SetRow(lbl, 3);

            col.Children.Add(bar);
            col.Children.Add(axis);
            col.Children.Add(lbl);
            Grid.SetColumn(col, i);
            MonthlyChartGrid.Children.Add(col);
        }
    }

    private void RenderRecentOrders()
    {
        RecentOrdersPanel.Children.Clear();
        var orders = AppSessionStore.Current.State?.Orders?.Take(8).ToList() ?? new();
        var secondary = ThemeHelper.TextSecondary(this);

        if (orders.Count == 0)
        {
            RecentOrdersPanel.Children.Add(new TextBlock
            {
                Text = "No orders recorded yet. Complete a sale in POS Terminal to see it live across Windows and Web.",
                Foreground = secondary,
                Margin = new Thickness(8, 10, 8, 10),
                TextWrapping = TextWrapping.Wrap
            });
            return;
        }

        foreach (var o in orders)
        {
            var row = new Grid { ColumnSpacing = 8, Padding = new Thickness(8, 8, 8, 8) };
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            row.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(110) });

            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = o.Voided ? $"{o.InvoiceNumber} · {o.CustomerOrTable} [VOIDED]" : $"{o.InvoiceNumber} · {o.CustomerOrTable}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 13 });
            left.Children.Add(new TextBlock { Text = $"{o.ShortDate} · {o.CashierName} · {o.DisplayStatus}", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(left, 0);

            var pay = new TextBlock { Text = o.PaymentMethod, FontSize = 12, VerticalAlignment = VerticalAlignment.Center, Foreground = secondary };
            Grid.SetColumn(pay, 1);

            var total = new TextBlock
            {
                Text = o.GrandTotalLabel,
                FontWeight = Microsoft.UI.Text.FontWeights.SemiBold,
                HorizontalAlignment = HorizontalAlignment.Right,
                VerticalAlignment = VerticalAlignment.Center
            };
            Grid.SetColumn(total, 2);

            row.Children.Add(left);
            row.Children.Add(pay);
            row.Children.Add(total);
            RecentOrdersPanel.Children.Add(row);
        }
    }

    private void RenderStockAlerts()
    {
        StockAlertsPanel.Children.Clear();
        var items = AppSessionStore.Current.State?.StockMonitor?.OrderBy(s => s.Percent).Take(5).ToList() ?? new();
        var secondary = ThemeHelper.TextSecondary(this);

        if (items.Count == 0)
        {
            StockAlertsPanel.Children.Add(new TextBlock { Text = "No material stock items tracked yet.", Foreground = secondary });
            return;
        }

        var canAdjust = AppSessionStore.Current.HasPermission("inventory:adjust");
        foreach (var s in items)
        {
            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel { Spacing = 4 };
            info.Children.Add(new TextBlock { Text = $"{s.Name} ({s.QtyLabel})", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            info.Children.Add(new ProgressBar { Value = s.Percent, Maximum = 100 });
            Grid.SetColumn(info, 0);
            grid.Children.Add(info);

            if (canAdjust && s.CurrentQty < s.ReorderTarget)
            {
                var btn = new Button { Content = "Restock", VerticalAlignment = VerticalAlignment.Center };
                btn.Click += async (_, _) =>
                {
                    btn.IsEnabled = false;
                    try
                    {
                        var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { reorderStockId = s.Id });
                        AppSessionStore.Current.ApplyUpdatedState(updated);
                    }
                    catch (Exception ex)
                    {
                        btn.IsEnabled = true;
                        await new ContentDialog { XamlRoot = XamlRoot, Title = "Restock failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                    }
                };
                Grid.SetColumn(btn, 1);
                grid.Children.Add(btn);
            }

            StockAlertsPanel.Children.Add(grid);
        }
    }

    private void RenderWaitingTasks()
    {
        TasksPanel.Children.Clear();
        var tasks = AppSessionStore.Current.State?.WaitingTasks?.Where(t => t.Status == "PENDING").Take(5).ToList() ?? new();
        var secondary = ThemeHelper.TextSecondary(this);

        if (tasks.Count == 0)
        {
            TasksPanel.Children.Add(new TextBlock { Text = "No pending approvals.", Foreground = secondary });
            return;
        }

        foreach (var task in tasks)
        {
            var grid = new Grid { ColumnSpacing = 8 };
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            grid.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var info = new StackPanel();
            info.Children.Add(new TextBlock { Text = $"{task.ReferenceCode} · {task.Title}", FontSize = 13, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            info.Children.Add(new TextBlock { Text = task.Subtitle, FontSize = 11, Foreground = secondary });
            Grid.SetColumn(info, 0);
            grid.Children.Add(info);

            var approveBtn = new Button { Content = "Approve", VerticalAlignment = VerticalAlignment.Center };
            approveBtn.Click += async (_, _) =>
            {
                approveBtn.IsEnabled = false;
                try
                {
                    var updated = await AppSessionStore.Current.Api.UpdateStateAsync(new { approveTaskId = task.Id });
                    AppSessionStore.Current.ApplyUpdatedState(updated);
                }
                catch (Exception ex)
                {
                    approveBtn.IsEnabled = true;
                    await new ContentDialog { XamlRoot = XamlRoot, Title = "Approval failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                }
            };
            Grid.SetColumn(approveBtn, 1);
            grid.Children.Add(approveBtn);

            TasksPanel.Children.Add(grid);
        }
    }
}
