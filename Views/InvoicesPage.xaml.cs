using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Controls;
using StackLyra_ERP_WinUI.Services;

namespace StackLyra_ERP_WinUI.Views;

public sealed partial class InvoicesPage : Page
{
    public InvoicesPage()
    {
        InitializeComponent();
        Loaded += OnLoaded;
        Unloaded += OnUnloaded;
    }

    private void OnLoaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged += OnStateChanged;
        RenderInvoices();
    }

    private void OnUnloaded(object sender, RoutedEventArgs e)
    {
        AppSessionStore.Current.StateChanged -= OnStateChanged;
    }

    private void OnStateChanged() => DispatcherQueue.TryEnqueue(RenderInvoices);
    private async void OnRefreshClick(object sender, RoutedEventArgs e) => await AppSessionStore.Current.RefreshWorkspaceAsync();

    private void RenderInvoices()
    {
        InvoicesPanel.Children.Clear();
        var list = AppSessionStore.Current.State?.ErpInvoices ?? new();
        var secondary = ThemeHelper.TextSecondary(this);

        if (list.Count == 0)
        {
            InvoicesPanel.Children.Add(new TextBlock { Text = "No ERP invoices yet. Use 'New invoice' in the command bar.", Foreground = secondary, Margin = new Thickness(8, 12, 8, 12) });
            return;
        }

        bool canVoid = AppSessionStore.Current.HasPermission("invoices:delete");
        foreach (var inv in list)
        {
            var g = new Grid { ColumnSpacing = 12, Padding = new Thickness(8, 8, 8, 8) };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(100) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(120) });
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(90) });

            var left = new StackPanel();
            left.Children.Add(new TextBlock { Text = $"{inv.InvoiceNumber} · {inv.CustomerName}", FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, FontSize = 13 });
            left.Children.Add(new TextBlock { Text = $"Due {inv.DueDate} · {inv.CustomerEmail}", FontSize = 11, Foreground = secondary });
            Grid.SetColumn(left, 0);

            var status = new TextBlock { Text = inv.Status, FontSize = 12, Foreground = secondary, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(status, 1);

            var amt = new TextBlock { Text = inv.AmountLabel, FontWeight = Microsoft.UI.Text.FontWeights.SemiBold, HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
            Grid.SetColumn(amt, 2);

            g.Children.Add(left);
            g.Children.Add(status);
            g.Children.Add(amt);

            if (canVoid && inv.Status != "CANCELLED")
            {
                var voidBtn = new Button { Content = "Void", HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center };
                voidBtn.Click += async (_, _) =>
                {
                    voidBtn.IsEnabled = false;
                    try
                    {
                        await AppSessionStore.Current.Api.PostInvoiceAsync(new { action = "VOID", invoiceId = inv.Id });
                        await AppSessionStore.Current.RefreshWorkspaceAsync();
                    }
                    catch (Exception ex)
                    {
                        voidBtn.IsEnabled = true;
                        await new ContentDialog { XamlRoot = XamlRoot, Title = "Void invoice failed", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
                    }
                };
                Grid.SetColumn(voidBtn, 3);
                g.Children.Add(voidBtn);
            }

            InvoicesPanel.Children.Add(g);
        }
    }

    private async void OnCreateInvoiceClick(object sender, RoutedEventArgs e)
    {
        var custBox = new TextBox { Header = "Customer name", PlaceholderText = "e.g. Acme Corporate Catering" };
        var emailBox = new TextBox { Header = "Customer email", PlaceholderText = "billing@acme.com" };
        var descBox = new TextBox { Header = "Line item description", Text = "Corporate Catering Service" };
        var amtBox = new NumberBox { Header = "Amount (PKR)", Value = 25000, Minimum = 0, SpinButtonPlacementMode = NumberBoxSpinButtonPlacementMode.Compact };

        var panel = new StackPanel { Spacing = 10, MinWidth = 360 };
        panel.Children.Add(custBox);
        panel.Children.Add(emailBox);
        panel.Children.Add(descBox);
        panel.Children.Add(amtBox);

        var dialog = new ContentDialog
        {
            XamlRoot = XamlRoot,
            Title = "New ERP invoice",
            Content = panel,
            PrimaryButtonText = "Issue invoice",
            CloseButtonText = "Cancel",
            DefaultButton = ContentDialogButton.Primary
        };
        if (await dialog.ShowAsync() != ContentDialogResult.Primary || string.IsNullOrWhiteSpace(custBox.Text)) return;

        long minor = (long)Math.Round((double.IsNaN(amtBox.Value) ? 0 : amtBox.Value) * 100);
        var today = DateTime.Today.ToString("yyyy-MM-dd");
        var due = DateTime.Today.AddDays(30).ToString("yyyy-MM-dd");

        try
        {
            await AppSessionStore.Current.Api.PostInvoiceAsync(new
            {
                action = "CREATE",
                invoice = new
                {
                    customerName = custBox.Text.Trim(),
                    customerEmail = emailBox.Text.Trim(),
                    customerInitials = custBox.Text.Trim()[..Math.Min(2, custBox.Text.Trim().Length)].ToUpperInvariant(),
                    issuedDate = today,
                    dueDate = due,
                    paymentTerms = "NET_30",
                    currency = "PKR",
                    status = "SENT",
                    discountPercent = 0,
                    amountMinor = minor,
                    paymentMethodsAllowed = new[] { "BANK_TRANSFER", "CASH" },
                    settings = new { paymentReminders = true, attachPdfCopy = true, allowPartialPayments = false },
                    items = new[]
                    {
                        new { id = Guid.NewGuid().ToString("N")[..8], description = descBox.Text.Trim(), quantity = 1, unitPriceMinor = minor, taxPercent = 0 }
                    }
                }
            });
            await AppSessionStore.Current.RefreshWorkspaceAsync();
        }
        catch (Exception ex)
        {
            await new ContentDialog { XamlRoot = XamlRoot, Title = "Error", Content = ex.Message, CloseButtonText = "OK" }.ShowAsync();
        }
    }
}
