using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class ReportsPage : Page
{
    private List<ImmutableAuditLog> _auditLogs = new();

    public ReportsPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void OnSectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (SummaryContainer == null) return;
        bool isSummary = sender.SelectedItem?.Tag?.ToString() != "audit";
        SummaryContainer.Visibility = isSummary ? Visibility.Visible : Visibility.Collapsed;
        AuditContainer.Visibility = isSummary ? Visibility.Collapsed : Visibility.Visible;
    }

    private async Task LoadAsync()
    {
        if (AppSessionStore.Current.HasPermission("accounting:ledger:view"))
        {
            try
            {
                var page = await AppSessionStore.Current.Api.GetAuditPageAsync(limit: 100);
                _auditLogs = page.Items;
            }
            catch
            {
                _auditLogs = AppSessionStore.Current.State?.ImmutableAuditLogs ?? new();
            }
        }
        RenderAll();
    }

    private async void OnRefreshClick(object sender, RoutedEventArgs e)
    {
        await AppSessionStore.Current.RefreshWorkspaceAsync();
        await LoadAsync();
    }

    private void RenderAll()
    {
        var summary = AppSessionStore.Current.Summary;
        var subtle = ThemeHelper.SubtleBg(this);
        var secondary = ThemeHelper.TextSecondary(this);

        SummaryPanel.Children.Clear();
        if (summary?.Orders != null)
        {
            void AddRow(string label, string val)
            {
                var b = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid();
                g.Children.Add(new TextBlock { Text = label, Foreground = secondary });
                g.Children.Add(new TextBlock { Text = val, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right });
                b.Child = g;
                SummaryPanel.Children.Add(b);
            }

            AddRow("Total orders (all-time)", summary.Orders.Count.ToString("N0"));
            AddRow("All-time revenue", $"PKR {(summary.Orders.RevenueMinor / 100.0):N0}");
            AddRow("Total PRA sales tax collected", $"PKR {(summary.Orders.TaxMinor / 100.0):N0}");
            AddRow("Today", $"{summary.Orders.Ranges?.Today?.Count ?? 0} orders · PKR {((summary.Orders.Ranges?.Today?.RevenueMinor ?? 0) / 100.0):N0}");
            AddRow("Last 7 days", $"{summary.Orders.Ranges?.Week?.Count ?? 0} orders · PKR {((summary.Orders.Ranges?.Week?.RevenueMinor ?? 0) / 100.0):N0}");
            AddRow("This month", $"{summary.Orders.Ranges?.Month?.Count ?? 0} orders · PKR {((summary.Orders.Ranges?.Month?.RevenueMinor ?? 0) / 100.0):N0}");
            AddRow("This quarter", $"{summary.Orders.Ranges?.Quarter?.Count ?? 0} orders · PKR {((summary.Orders.Ranges?.Quarter?.RevenueMinor ?? 0) / 100.0):N0}");
            AddRow("Posted ledger vouchers", summary.LedgerCount.ToString("N0"));
            AddRow("Immutable audit entries", summary.AuditCount.ToString("N0"));
        }

        AuditPanel.Children.Clear();
        if (_auditLogs.Count == 0)
            AuditPanel.Children.Add(new TextBlock { Text = "No audit entries available (or restricted to Admin role).", Foreground = secondary });
        else
            foreach (var log in _auditLogs)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 8, 12, 8) };
                var sp = new StackPanel { Spacing = 2 };
                sp.Children.Add(new TextBlock { Text = $"[{log.Module} · {log.Action}] {log.Summary}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, TextWrapping = TextWrapping.Wrap });
                sp.Children.Add(new TextBlock { Text = $"{log.ShortDate} · {log.ActorName} ({log.ActorRole}) · {log.EntityType}", FontSize = 11, Foreground = secondary });
                card.Child = sp;
                AuditPanel.Children.Add(card);
            }
    }
}
