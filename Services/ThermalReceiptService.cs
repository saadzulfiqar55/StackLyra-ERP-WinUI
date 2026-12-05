using System.Text;
using StackLyra_ERP_WinUI.Models;

namespace StackLyra_ERP_WinUI.Services;

/// <summary>
/// Generates 80mm thermal POS receipts, Kitchen Order Tickets (KOT), and raw ESC/POS byte streams.
/// Supports PRA Punjab & FBR Pakistan fiscal headers, POS service fee, and Void/Credit Note banners.
/// </summary>
public static class ThermalReceiptService
{
    private const int LineWidth = 42;

    public static string FormatReceiptText(Order order, TenantOrganization? tenant, PRAConfig? pra)
    {
        var sb = new StringBuilder();
        var brand = tenant?.DisplayTitle ?? pra?.RestaurantName ?? "StackLyra ERP";
        var authority = pra?.ResolvedAuthority == "FBR_PAKISTAN" ? "FBR" : "PRA";

        if (order.Voided)
        {
            sb.AppendLine(Center("*** VOIDED / CREDIT NOTE ***"));
            if (!string.IsNullOrWhiteSpace(order.VoidCreditNoteNumber))
                sb.AppendLine(Center($"Credit Note: {order.VoidCreditNoteNumber}"));
            if (!string.IsNullOrWhiteSpace(order.VoidReason))
                sb.AppendLine(Center($"Reason: {order.VoidReason}"));
            sb.AppendLine(Divider('='));
        }

        sb.AppendLine(Center(brand.ToUpperInvariant()));
        if (!string.IsNullOrWhiteSpace(pra?.BranchName))
            sb.AppendLine(Center(pra.BranchName));
        if (!string.IsNullOrWhiteSpace(pra?.Ntn))
            sb.AppendLine(Center($"NTN: {pra.Ntn}  POS: {pra.PosId}"));
        sb.AppendLine(Divider('='));

        sb.AppendLine(Pair("Invoice:", order.InvoiceNumber));
        sb.AppendLine(Pair("Date:", order.ShortDate));
        sb.AppendLine(Pair("Type:", order.OrderType));
        if (!string.IsNullOrWhiteSpace(order.TableNumber))
            sb.AppendLine(Pair("Table:", order.TableNumber!));
        if (!string.IsNullOrWhiteSpace(order.CustomerName))
            sb.AppendLine(Pair("Customer:", order.CustomerName!));
        sb.AppendLine(Pair("Cashier:", order.CashierName));
        sb.AppendLine(Divider('-'));

        sb.AppendLine($"{"ITEM",-24}{"QTY",4}{"TOTAL",14}");
        sb.AppendLine(Divider('-'));

        foreach (var item in order.Items)
        {
            var title = $"{item.Name} ({item.VariantName})";
            if (title.Length > 24) title = title[..24];
            sb.AppendLine($"{title,-24}{item.Quantity,4}{item.LineTotal,14:N0}");
        }

        sb.AppendLine(Divider('-'));
        if (order.TaxBreakdown != null)
        {
            sb.AppendLine(Pair("Subtotal:", $"PKR {order.TaxBreakdown.GrossSubtotal:N0}"));
            if (order.DiscountAmount > 0)
                sb.AppendLine(Pair("Discount:", $"-PKR {order.DiscountAmount:N0}"));
            if (order.TaxBreakdown.ServiceCharge > 0)
                sb.AppendLine(Pair("Service Charge:", $"PKR {order.TaxBreakdown.ServiceCharge:N0}"));
            if ((order.TaxBreakdown.PosServiceFee ?? 0) > 0)
                sb.AppendLine(Pair($"{authority} POS Fee:", $"PKR {order.TaxBreakdown.PosServiceFee:N0}"));
            sb.AppendLine(Pair($"Sales Tax ({order.TaxBreakdown.EffectiveTaxRateLabel}):", $"PKR {order.TaxBreakdown.TotalSalesTax:N0}"));
            sb.AppendLine(Divider('='));
            sb.AppendLine(Pair("GRAND TOTAL:", $"PKR {order.TaxBreakdown.GrandTotal:N0}"));
        }

        sb.AppendLine(Divider('-'));
        sb.AppendLine(Pair("Payment:", order.PaymentMethod));
        if (order.CashPaid > 0)
            sb.AppendLine(Pair("Cash Paid:", $"PKR {order.CashPaid:N0}"));
        if (order.CardPaid > 0)
            sb.AppendLine(Pair("Card Paid:", $"PKR {order.CardPaid:N0}"));
        if (order.ChangeReturned > 0)
            sb.AppendLine(Pair("Change:", $"PKR {order.ChangeReturned:N0}"));

        if (!string.IsNullOrWhiteSpace(order.PraInvoiceNumber))
        {
            sb.AppendLine(Divider('-'));
            sb.AppendLine(Center($"{authority} Invoice: {order.PraInvoiceNumber}"));
            sb.AppendLine(Center($"Sync Status: {order.PraSyncStatus}"));
        }

        sb.AppendLine(Divider('='));
        sb.AppendLine(Center($"Powered by StackLyra ERP v{AppConfig.AppVersion}"));
        sb.AppendLine(Center("Thank you for your business!"));
        return sb.ToString();
    }

    public static string FormatKotText(Order order)
    {
        var sb = new StringBuilder();
        sb.AppendLine(Center("*** KITCHEN ORDER TICKET ***"));
        sb.AppendLine(Divider('='));
        sb.AppendLine(Pair("Order:", order.InvoiceNumber));
        sb.AppendLine(Pair("Type:", order.OrderType));
        if (!string.IsNullOrWhiteSpace(order.TableNumber))
            sb.AppendLine(Pair("Table:", order.TableNumber!));
        if (!string.IsNullOrWhiteSpace(order.WaiterName))
            sb.AppendLine(Pair("Server:", order.WaiterName!));
        sb.AppendLine(Pair("Time:", order.ShortDate));
        sb.AppendLine(Divider('-'));

        foreach (var group in order.Items.GroupBy(i => i.KitchenStation))
        {
            sb.AppendLine($"[ {group.Key} ]");
            foreach (var item in group)
                sb.AppendLine($"  {item.Quantity}x {item.Name} ({item.VariantName})");
            sb.AppendLine();
        }
        sb.AppendLine(Divider('='));
        return sb.ToString();
    }

    /// <summary>
    /// Builds raw ESC/POS bytes (Init + Text + Feed + Partial Cut) ready for USB/LAN/Serial thermal printers.
    /// </summary>
    public static byte[] BuildEscPosBytes(string receiptText, bool openCashDrawer = false)
    {
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x1B, 0x40 }); // ESC @
        if (openCashDrawer)
            ms.Write(new byte[] { 0x1B, 0x70, 0x00, 0x19, 0xFA }); // RJ11 drawer kick
        ms.Write(Encoding.ASCII.GetBytes(receiptText + "\n\n\n\n"));
        ms.Write(new byte[] { 0x1D, 0x56, 0x42, 0x00 }); // GS V partial cut
        return ms.ToArray();
    }

    public static string ExportEscPosToSpoolFile(Order order, string receiptText, bool openCashDrawer = false)
    {
        var dir = Path.Combine(
            Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "StackLyraERP", "Receipts");
        Directory.CreateDirectory(dir);
        var safeInv = string.Concat(order.InvoiceNumber.Select(c => Path.GetInvalidFileNameChars().Contains(c) ? '_' : c));
        var path = Path.Combine(dir, $"{safeInv}_{DateTime.Now:yyyyMMdd_HHmmss}.escpos.bin");
        File.WriteAllBytes(path, BuildEscPosBytes(receiptText, openCashDrawer));
        return path;
    }

    private static string Center(string text)
    {
        if (text.Length >= LineWidth) return text;
        int pad = (LineWidth - text.Length) / 2;
        return new string(' ', pad) + text;
    }

    private static string Pair(string left, string right)
    {
        int gap = Math.Max(1, LineWidth - left.Length - right.Length);
        return left + new string(' ', gap) + right;
    }

    private static string Divider(char c) => new(c, LineWidth);
}
