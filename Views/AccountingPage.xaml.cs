using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Models;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class AccountingPage : Page
{
    private List<LedgerEntry> _ledgerEntries = new();

    public AccountingPage()
    {
        InitializeComponent();
        Loaded += async (_, _) => await LoadAsync();
    }

    private void OnSectionChanged(SelectorBar sender, SelectorBarSelectionChangedEventArgs args)
    {
        if (PartiesContainer == null) return;
        var tag = sender.SelectedItem?.Tag?.ToString() ?? "parties";
        PartiesContainer.Visibility = tag == "parties" ? Visibility.Visible : Visibility.Collapsed;
        LedgerContainer.Visibility = tag == "ledger" ? Visibility.Visible : Visibility.Collapsed;
        PeriodsContainer.Visibility = tag == "periods" ? Visibility.Visible : Visibility.Collapsed;
    }

    private async Task LoadAsync()
    {
        try
        {
            var page = await AppSessionStore.Current.Api.GetLedgerPageAsync(limit: 100);
            _ledgerEntries = page.Items;
        }
        catch
        {
            _ledgerEntries = AppSessionStore.Current.State?.Ledger ?? new();
        }
        RenderAll();
    }

    private async void OnReloadClick(object sender, RoutedEventArgs e)
    {
        await AppSessionStore.Current.RefreshWorkspaceAsync();
        await LoadAsync();
    }

    private void RenderAll()
    {
        var subtle = ThemeHelper.SubtleBg(this);
        var secondary = ThemeHelper.TextSecondary(this);

        PartiesPanel.Children.Clear();
        var parties = AppSessionStore.Current.State?.Parties ?? new();
        if (parties.Count == 0)
            PartiesPanel.Children.Add(new TextBlock { Text = "No Khata party accounts yet.", Foreground = secondary });
        else
            foreach (var p in parties)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid();
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = $"{p.Name} ({p.Type})", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                left.Children.Add(new TextBlock { Text = $"Phone: {p.Phone} · Credit limit: PKR {p.CreditLimit:N0}", FontSize = 11, Foreground = secondary });
                Grid.SetColumn(left, 0);

                var bal = new TextBlock { Text = p.BalanceLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center };
                Grid.SetColumn(bal, 1);

                g.Children.Add(left);
                g.Children.Add(bal);
                card.Child = g;
                PartiesPanel.Children.Add(card);
            }

        LedgerPanel.Children.Clear();
        if (_ledgerEntries.Count == 0)
            LedgerPanel.Children.Add(new TextBlock { Text = "No ledger vouchers posted yet.", Foreground = secondary });
        else
            foreach (var e in _ledgerEntries)
            {
                var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
                var g = new Grid { ColumnSpacing = 12 };
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
                g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

                var left = new StackPanel();
                left.Children.Add(new TextBlock { Text = $"{e.VoucherNo} · {e.PartyName}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
                left.Children.Add(new TextBlock { Text = $"{e.ShortDate} · {e.Description} ({e.PaymentMode})", FontSize = 11, Foreground = secondary, TextWrapping = TextWrapping.Wrap });
                Grid.SetColumn(left, 0);

                var right = new StackPanel { HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                right.Children.Add(new TextBlock { Text = $"Dr: {e.DebitLabel}  |  Cr: {e.CreditLabel}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 12 });
                right.Children.Add(new TextBlock { Text = $"Bal: PKR {e.BalanceAfter:N0}", FontSize = 11, Foreground = secondary, HorizontalAlignment = HorizontalAlignment.Right });
                Grid.SetColumn(right, 1);

                g.Children.Add(left);
                g.Children.Add(right);
                card.Child = g;
                LedgerPanel.Children.Add(card);
            }

        PeriodsPanel.Children.Clear();
        var periods = AppSessionStore.Current.State?.FiscalPeriods ?? new();
        bool canClose = AppSessionStore.Current.HasPermission("accounting:period:close");
        foreach (var fp in periods)
        {
            var card = new Border { Background = subtle, CornerRadius = new CornerRadius(6), Padding = new Thickness(12, 10, 12, 10) };
            var g = new Grid();
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });

            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = $"{fp.Label} ({fp.PeriodKey})", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold });
            left.Children.Add(new TextBlock { Text = fp.IsLocked ? $"Locked by {fp.LockedBy}" : "Open for posting", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(left, 0);

            var right = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 10, VerticalAlignment = VerticalAlignment.Center };
            right.Children.Add(new TextBlock { Text = fp.StatusLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, VerticalAlignment = VerticalAlignment.Center });
            if (canClose)
            {
                var btn = new Button { Content = fp.IsLocked ? "Unlock" : "Lock period" };
                btn.Click += async (_, _) =>
                {
                    btn.IsEnabled = false;
                    try
                    {
                        await AppSessionStore.Current.Api.PostLedgerAsync(new { action = "TOGGLE_FISCAL_PERIOD", periodKey = fp.PeriodKey });
                        await AppSessionStore.Current.RefreshWorkspaceAsync();
                        RenderAll();
                    }
                    catch (Exception ex)
                    {
                        btn.IsEnabled = true;
                        await new ContentDialog { XamlRoot = XamlRoot, Title = "Fiscal period update failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                    }
                };
                right.Children.Add(btn);
            }
            Grid.SetColumn(right, 1);

            g.Children.Add(left);
            g.Children.Add(right);
            card.Child = g;
            PeriodsPanel.Children.Add(card);
        }
    }
}
