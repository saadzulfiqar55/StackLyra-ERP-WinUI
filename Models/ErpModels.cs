using System.Text.Json.Serialization;

namespace StackLyra_ERP_WinUI.Models;

public sealed class AuthResponse
{
    [JsonPropertyName("authenticated")] public bool Authenticated { get; set; }
    [JsonPropertyName("user")] public UserProfile? User { get; set; }
    [JsonPropertyName("tenant")] public TenantOrganization? Tenant { get; set; }
    [JsonPropertyName("activeSession")] public ActiveSession? ActiveSession { get; set; }
    [JsonPropertyName("sessionAuditLogs")] public List<SessionAuditLog> SessionAuditLogs { get; set; } = new();
    [JsonPropertyName("error")] public string? Error { get; set; }
    [JsonPropertyName("code")] public string? Code { get; set; }
}

public sealed class ActiveSession
{
    [JsonPropertyName("sessionId")] public string SessionId { get; set; } = "";
    [JsonPropertyName("tenantId")] public string TenantId { get; set; } = "";
    [JsonPropertyName("tenantSlug")] public string? TenantSlug { get; set; }
    [JsonPropertyName("branchId")] public string? BranchId { get; set; }
    [JsonPropertyName("userId")] public string UserId { get; set; } = "";
    [JsonPropertyName("userName")] public string UserName { get; set; } = "";
    [JsonPropertyName("userRole")] public string UserRole { get; set; } = "";
    [JsonPropertyName("membershipRole")] public string? MembershipRole { get; set; }
    [JsonPropertyName("userTitle")] public string UserTitle { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("authMethod")] public string AuthMethod { get; set; } = "";
    [JsonPropertyName("issuedAt")] public string IssuedAt { get; set; } = "";
    [JsonPropertyName("expiresAt")] public string ExpiresAt { get; set; } = "";
}

public sealed class TenantBranding
{
    [JsonPropertyName("displayName")] public string? DisplayName { get; set; }
    [JsonPropertyName("logoDataUrl")] public string? LogoDataUrl { get; set; }
}

public sealed class TenantSubscription
{
    [JsonPropertyName("planId")] public string PlanId { get; set; } = "growth";
    [JsonPropertyName("status")] public string Status { get; set; } = "ACTIVE";
    [JsonPropertyName("billingCycle")] public string BillingCycle { get; set; } = "MONTHLY";
    [JsonPropertyName("provider")] public string Provider { get; set; } = "TRIAL";
    [JsonPropertyName("currentPeriodEnd")] public string CurrentPeriodEnd { get; set; } = "";
    [JsonPropertyName("maxSeats")] public int MaxSeats { get; set; }
    [JsonPropertyName("maxBranches")] public int MaxBranches { get; set; }
    [JsonPropertyName("maxProducts")] public int MaxProducts { get; set; }
    [JsonPropertyName("features")] public List<string> Features { get; set; } = new();
}

public sealed class TenantOrganization
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("slug")] public string Slug { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("segment")] public string Segment { get; set; } = "HYBRID";
    [JsonPropertyName("invoicePrefix")] public string InvoicePrefix { get; set; } = "SL";
    [JsonPropertyName("ownerUserId")] public string OwnerUserId { get; set; } = "";
    [JsonPropertyName("ownerEmail")] public string OwnerEmail { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "ACTIVE";
    [JsonPropertyName("planId")] public string PlanId { get; set; } = "growth";
    [JsonPropertyName("subscription")] public TenantSubscription? Subscription { get; set; }
    [JsonPropertyName("branding")] public TenantBranding? Branding { get; set; }
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = "";
    [JsonPropertyName("updatedAt")] public string UpdatedAt { get; set; } = "";

    [JsonIgnore] public string DisplayTitle => !string.IsNullOrWhiteSpace(Branding?.DisplayName) ? Branding!.DisplayName! : Name;
}

public sealed class UserLegacyPermissions
{
    [JsonPropertyName("canEditPraSettings")] public bool CanEditPraSettings { get; set; }
    [JsonPropertyName("canManageMenuPricing")] public bool CanManageMenuPricing { get; set; }
    [JsonPropertyName("canApproveDiscounts")] public bool CanApproveDiscounts { get; set; }
    [JsonPropertyName("canManageKhata")] public bool CanManageKhata { get; set; }
    [JsonPropertyName("canViewFinancialReports")] public bool CanViewFinancialReports { get; set; }
}

public sealed class UserProfile
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("tenantId")] public string TenantId { get; set; } = "";
    [JsonPropertyName("tenantSlug")] public string? TenantSlug { get; set; }
    [JsonPropertyName("branchId")] public string? BranchId { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("username")] public string? Username { get; set; }
    [JsonPropertyName("role")] public string Role { get; set; } = "CASHIER";
    [JsonPropertyName("membershipRole")] public string? MembershipRole { get; set; }
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("email")] public string Email { get; set; } = "";
    [JsonPropertyName("authType")] public string? AuthType { get; set; }
    [JsonPropertyName("avatarInitials")] public string AvatarInitials { get; set; } = "US";
    [JsonPropertyName("badgeColor")] public string BadgeColor { get; set; } = "slate";
    [JsonPropertyName("lockedUntil")] public string? LockedUntil { get; set; }
    [JsonPropertyName("granularPermissions")] public List<string>? GranularPermissions { get; set; }
    [JsonPropertyName("permissions")] public UserLegacyPermissions? Permissions { get; set; }
}

public sealed class PRAConfig
{
    [JsonPropertyName("restaurantName")] public string RestaurantName { get; set; } = "";
    [JsonPropertyName("branchName")] public string BranchName { get; set; } = "";
    [JsonPropertyName("ntn")] public string Ntn { get; set; } = "";
    [JsonPropertyName("strn")] public string Strn { get; set; } = "";
    [JsonPropertyName("posId")] public string PosId { get; set; } = "";
    [JsonPropertyName("imsEndpointUrl")] public string ImsEndpointUrl { get; set; } = "";
    [JsonPropertyName("apiToken")] public string ApiToken { get; set; } = "";
    [JsonPropertyName("hasApiToken")] public bool HasApiToken { get; set; }
    [JsonPropertyName("fiscalAuthority")] public string? FiscalAuthority { get; set; }
    [JsonPropertyName("integrationMode")] public string? IntegrationMode { get; set; }
    [JsonPropertyName("localImsUrl")] public string? LocalImsUrl { get; set; }
    [JsonPropertyName("posServiceFeePkr")] public double? PosServiceFeePkr { get; set; }
    [JsonPropertyName("cashTaxRate")] public double CashTaxRate { get; set; } = 16;
    [JsonPropertyName("cardTaxRate")] public double CardTaxRate { get; set; } = 5;
    [JsonPropertyName("retailTaxRate")] public double RetailTaxRate { get; set; } = 18;
    [JsonPropertyName("serviceChargePercent")] public double ServiceChargePercent { get; set; } = 0;
    [JsonPropertyName("praLiveMode")] public bool PraLiveMode { get; set; }

    [JsonIgnore] public string ResolvedAuthority => FiscalAuthority == "FBR_PAKISTAN" ? "FBR_PAKISTAN" : "PRA_PUNJAB";
    [JsonIgnore] public string ResolvedMode => IntegrationMode is "SIMULATED" or "CLOUD_API" or "LOCAL_IMS"
        ? IntegrationMode
        : (PraLiveMode ? "CLOUD_API" : "SIMULATED");
}

public sealed class ProductVariant
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "Standard";
    [JsonPropertyName("price")] public double Price { get; set; }
    [JsonPropertyName("costPrice")] public double CostPrice { get; set; }
    [JsonPropertyName("priceMinor")] public long? PriceMinor { get; set; }
    [JsonPropertyName("stockQty")] public int? StockQty { get; set; }

    [JsonIgnore] public string DisplayLabel => $"{Name} — PKR {Price:N0}";
}

public sealed class Product
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("tenantId")] public string? TenantId { get; set; }
    [JsonPropertyName("branchId")] public string? BranchId { get; set; }
    [JsonPropertyName("code")] public string Code { get; set; } = "";
    [JsonPropertyName("barcode")] public string? Barcode { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameUrdu")] public string NameUrdu { get; set; } = "";
    [JsonPropertyName("segment")] public string Segment { get; set; } = "RESTAURANT";
    [JsonPropertyName("category")] public string Category { get; set; } = "General";
    [JsonPropertyName("kitchenStation")] public string KitchenStation { get; set; } = "KARAHI_HANDI";
    [JsonPropertyName("taxMode")] public string TaxMode { get; set; } = "EXCLUSIVE";
    [JsonPropertyName("stockQty")] public int StockQty { get; set; }
    [JsonPropertyName("unit")] public string Unit { get; set; } = "Portion";
    [JsonPropertyName("variants")] public List<ProductVariant> Variants { get; set; } = new();
    [JsonPropertyName("popular")] public bool? Popular { get; set; }
    [JsonPropertyName("imageUrl")] public string? ImageUrl { get; set; }
    [JsonPropertyName("isArchived")] public bool? IsArchived { get; set; }

    [JsonIgnore] public double StartingPrice => Variants.Count > 0 ? Variants.Min(v => v.Price) : 0;
    [JsonIgnore] public string PriceLabel => $"PKR {StartingPrice:N0}";
    [JsonIgnore] public string StockLabel => $"{StockQty} {Unit}";
}

public sealed class CartItem
{
    [JsonPropertyName("cartItemId")] public string CartItemId { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("productId")] public string ProductId { get; set; } = "";
    [JsonPropertyName("code")] public string Code { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("nameUrdu")] public string NameUrdu { get; set; } = "";
    [JsonPropertyName("segment")] public string Segment { get; set; } = "RESTAURANT";
    [JsonPropertyName("kitchenStation")] public string KitchenStation { get; set; } = "KARAHI_HANDI";
    [JsonPropertyName("variantId")] public string VariantId { get; set; } = "";
    [JsonPropertyName("variantName")] public string VariantName { get; set; } = "";
    [JsonPropertyName("unitPrice")] public double UnitPrice { get; set; }
    [JsonPropertyName("quantity")] public int Quantity { get; set; } = 1;
    [JsonPropertyName("taxMode")] public string TaxMode { get; set; } = "EXCLUSIVE";
    [JsonPropertyName("notes")] public string? Notes { get; set; }

    [JsonIgnore] public double LineTotal => UnitPrice * Quantity;
    [JsonIgnore] public string LineTotalLabel => $"PKR {LineTotal:N0}";
}

public sealed class TaxBreakdown
{
    [JsonPropertyName("grossSubtotal")] public double GrossSubtotal { get; set; }
    [JsonPropertyName("discountAmount")] public double DiscountAmount { get; set; }
    [JsonPropertyName("taxableAmount")] public double TaxableAmount { get; set; }
    [JsonPropertyName("exemptAmount")] public double ExemptAmount { get; set; }
    [JsonPropertyName("inclusiveTaxExtracted")] public double InclusiveTaxExtracted { get; set; }
    [JsonPropertyName("exclusiveTaxAdded")] public double ExclusiveTaxAdded { get; set; }
    [JsonPropertyName("totalSalesTax")] public double TotalSalesTax { get; set; }
    [JsonPropertyName("effectiveTaxRateLabel")] public string EffectiveTaxRateLabel { get; set; } = "";
    [JsonPropertyName("serviceCharge")] public double ServiceCharge { get; set; }
    [JsonPropertyName("posServiceFee")] public double? PosServiceFee { get; set; }
    [JsonPropertyName("grandTotal")] public double GrandTotal { get; set; }
    [JsonPropertyName("cashPortionTax")] public double CashPortionTax { get; set; }
    [JsonPropertyName("cardPortionTax")] public double CardPortionTax { get; set; }
    [JsonPropertyName("grandTotalMinor")] public long? GrandTotalMinor { get; set; }
}

public sealed class DoubleEntryLine
{
    [JsonPropertyName("accountCode")] public string AccountCode { get; set; } = "";
    [JsonPropertyName("accountName")] public string AccountName { get; set; } = "";
    [JsonPropertyName("debitMinor")] public long DebitMinor { get; set; }
    [JsonPropertyName("creditMinor")] public long CreditMinor { get; set; }
}

public sealed class Order
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("tenantId")] public string? TenantId { get; set; }
    [JsonPropertyName("idempotencyKey")] public string? IdempotencyKey { get; set; }
    [JsonPropertyName("invoiceNumber")] public string InvoiceNumber { get; set; } = "";
    [JsonPropertyName("usin")] public string Usin { get; set; } = "";
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = "";
    [JsonPropertyName("orderType")] public string OrderType { get; set; } = "DINE_IN";
    [JsonPropertyName("tableNumber")] public string? TableNumber { get; set; }
    [JsonPropertyName("waiterName")] public string? WaiterName { get; set; }
    [JsonPropertyName("customerName")] public string? CustomerName { get; set; }
    [JsonPropertyName("customerPhone")] public string? CustomerPhone { get; set; }
    [JsonPropertyName("khataAccountId")] public string? KhataAccountId { get; set; }
    [JsonPropertyName("items")] public List<CartItem> Items { get; set; } = new();
    [JsonPropertyName("discountAmount")] public double DiscountAmount { get; set; }
    [JsonPropertyName("serviceCharge")] public double ServiceCharge { get; set; }
    [JsonPropertyName("paymentMethod")] public string PaymentMethod { get; set; } = "CASH";
    [JsonPropertyName("cashPaid")] public double CashPaid { get; set; }
    [JsonPropertyName("cardPaid")] public double CardPaid { get; set; }
    [JsonPropertyName("changeReturned")] public double ChangeReturned { get; set; }
    [JsonPropertyName("taxBreakdown")] public TaxBreakdown? TaxBreakdown { get; set; }
    [JsonPropertyName("praInvoiceNumber")] public string PraInvoiceNumber { get; set; } = "";
    [JsonPropertyName("praQrPayload")] public string PraQrPayload { get; set; } = "";
    [JsonPropertyName("praSyncStatus")] public string PraSyncStatus { get; set; } = "";
    [JsonPropertyName("praResponseCode")] public string? PraResponseCode { get; set; }
    [JsonPropertyName("cashierName")] public string CashierName { get; set; } = "";
    [JsonPropertyName("isVoided")] public bool? IsVoided { get; set; }
    [JsonPropertyName("voidedAt")] public string? VoidedAt { get; set; }
    [JsonPropertyName("voidedBy")] public string? VoidedBy { get; set; }
    [JsonPropertyName("voidReason")] public string? VoidReason { get; set; }
    [JsonPropertyName("voidCreditNoteNumber")] public string? VoidCreditNoteNumber { get; set; }

    [JsonIgnore] public bool Voided => IsVoided == true;
    [JsonIgnore] public string DisplayStatus => Voided ? $"VOIDED ({VoidCreditNoteNumber ?? "CN"})" : PraSyncStatus;
    [JsonIgnore] public string GrandTotalLabel => $"PKR {(TaxBreakdown?.GrandTotal ?? 0):N0}";
    [JsonIgnore] public string ShortDate => DateTimeOffset.TryParse(CreatedAt, out var dt) ? dt.ToLocalTime().ToString("dd MMM HH:mm") : CreatedAt;
    [JsonIgnore] public string CustomerOrTable => !string.IsNullOrWhiteSpace(CustomerName) ? CustomerName! : (!string.IsNullOrWhiteSpace(TableNumber) ? $"Table {TableNumber}" : OrderType);
}

public sealed class CreateOrderResponse
{
    [JsonPropertyName("order")] public Order? Order { get; set; }
    [JsonPropertyName("praPayload")] public System.Text.Json.JsonElement? PraPayload { get; set; }
    [JsonPropertyName("fiscalMode")] public string? FiscalMode { get; set; }
    [JsonPropertyName("localImsUrl")] public string? LocalImsUrl { get; set; }
    [JsonPropertyName("praError")] public string? PraError { get; set; }
    [JsonPropertyName("db")] public WorkspaceState? Db { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
}

public sealed class VoidOrderResponse
{
    [JsonPropertyName("order")] public Order? Order { get; set; }
    [JsonPropertyName("creditNoteNumber")] public string? CreditNoteNumber { get; set; }
    [JsonPropertyName("creditNotePraPayload")] public System.Text.Json.JsonElement? CreditNotePraPayload { get; set; }
    [JsonPropertyName("fiscalMode")] public string? FiscalMode { get; set; }
    [JsonPropertyName("localImsUrl")] public string? LocalImsUrl { get; set; }
    [JsonPropertyName("db")] public WorkspaceState? Db { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
}

public sealed class PraConnectionCheck
{
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("detail")] public string Detail { get; set; } = "";
}

public sealed class PraTestConnectionResponse
{
    [JsonPropertyName("ok")] public bool Ok { get; set; }
    [JsonPropertyName("authority")] public string Authority { get; set; } = "";
    [JsonPropertyName("mode")] public string Mode { get; set; } = "";
    [JsonPropertyName("cloudEndpoint")] public string? CloudEndpoint { get; set; }
    [JsonPropertyName("localImsUrl")] public string? LocalImsUrl { get; set; }
    [JsonPropertyName("checks")] public List<PraConnectionCheck> Checks { get; set; } = new();
}

public sealed class PraSyncResponse
{
    [JsonPropertyName("order")] public Order? Order { get; set; }
    [JsonPropertyName("alreadySynced")] public bool AlreadySynced { get; set; }
    [JsonPropertyName("error")] public string? Error { get; set; }
}

public sealed class PartyAccount
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "CUSTOMER";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("ntnOrCnic")] public string? NtnOrCnic { get; set; }
    [JsonPropertyName("creditLimit")] public double CreditLimit { get; set; }
    [JsonPropertyName("currentBalance")] public double CurrentBalance { get; set; }
    [JsonPropertyName("currentBalanceMinor")] public long? CurrentBalanceMinor { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }

    [JsonIgnore] public string BalanceLabel => $"PKR {CurrentBalance:N0}";
}

public sealed class LedgerEntry
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = "";
    [JsonPropertyName("partyId")] public string PartyId { get; set; } = "";
    [JsonPropertyName("partyName")] public string PartyName { get; set; } = "";
    [JsonPropertyName("partyType")] public string PartyType { get; set; } = "";
    [JsonPropertyName("voucherNo")] public string VoucherNo { get; set; } = "";
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("paymentMode")] public string PaymentMode { get; set; } = "";
    [JsonPropertyName("debit")] public double Debit { get; set; }
    [JsonPropertyName("credit")] public double Credit { get; set; }
    [JsonPropertyName("balanceAfter")] public double BalanceAfter { get; set; }
    [JsonPropertyName("isReversal")] public bool? IsReversal { get; set; }
    [JsonPropertyName("isReversed")] public bool? IsReversed { get; set; }

    [JsonIgnore] public string ShortDate => DateTimeOffset.TryParse(CreatedAt, out var dt) ? dt.ToLocalTime().ToString("dd MMM HH:mm") : CreatedAt;
    [JsonIgnore] public string DebitLabel => Debit > 0 ? $"PKR {Debit:N0}" : "-";
    [JsonIgnore] public string CreditLabel => Credit > 0 ? $"PKR {Credit:N0}" : "-";
}

public sealed class CashierShift
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("openedAt")] public string OpenedAt { get; set; } = "";
    [JsonPropertyName("openedBy")] public string OpenedBy { get; set; } = "";
    [JsonPropertyName("openingFloatMinor")] public long OpeningFloatMinor { get; set; }
    [JsonPropertyName("cashSalesMinor")] public long CashSalesMinor { get; set; }
    [JsonPropertyName("cardSalesMinor")] public long CardSalesMinor { get; set; }
    [JsonPropertyName("expectedClosingCashMinor")] public long ExpectedClosingCashMinor { get; set; }
    [JsonPropertyName("countedClosingCashMinor")] public long? CountedClosingCashMinor { get; set; }
    [JsonPropertyName("varianceMinor")] public long? VarianceMinor { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "OPEN";
    [JsonPropertyName("closedAt")] public string? ClosedAt { get; set; }
}

public sealed class FiscalPeriod
{
    [JsonPropertyName("periodKey")] public string PeriodKey { get; set; } = "";
    [JsonPropertyName("label")] public string Label { get; set; } = "";
    [JsonPropertyName("isLocked")] public bool IsLocked { get; set; }
    [JsonPropertyName("lockedAt")] public string? LockedAt { get; set; }
    [JsonPropertyName("lockedBy")] public string? LockedBy { get; set; }
    [JsonIgnore] public string StatusLabel => IsLocked ? "LOCKED" : "OPEN";
}

public sealed class ErpInvoiceLineItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = Guid.NewGuid().ToString("N");
    [JsonPropertyName("description")] public string Description { get; set; } = "";
    [JsonPropertyName("quantity")] public double Quantity { get; set; } = 1;
    [JsonPropertyName("unitPriceMinor")] public long UnitPriceMinor { get; set; }
    [JsonPropertyName("taxPercent")] public double TaxPercent { get; set; }
}

public sealed class ErpInvoice
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("invoiceNumber")] public string InvoiceNumber { get; set; } = "";
    [JsonPropertyName("customerId")] public string CustomerId { get; set; } = "";
    [JsonPropertyName("customerName")] public string CustomerName { get; set; } = "";
    [JsonPropertyName("customerEmail")] public string CustomerEmail { get; set; } = "";
    [JsonPropertyName("issuedDate")] public string IssuedDate { get; set; } = "";
    [JsonPropertyName("dueDate")] public string DueDate { get; set; } = "";
    [JsonPropertyName("paymentTerms")] public string PaymentTerms { get; set; } = "NET_30";
    [JsonPropertyName("currency")] public string Currency { get; set; } = "PKR";
    [JsonPropertyName("status")] public string Status { get; set; } = "DRAFT";
    [JsonPropertyName("amountMinor")] public long AmountMinor { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("items")] public List<ErpInvoiceLineItem> Items { get; set; } = new();

    [JsonIgnore] public string AmountLabel => $"{Currency} {(AmountMinor / 100.0):N0}";
}

public sealed class StockLevelMonitorItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("sku")] public string Sku { get; set; } = "";
    [JsonPropertyName("currentQty")] public double CurrentQty { get; set; }
    [JsonPropertyName("reorderTarget")] public double ReorderTarget { get; set; }
    [JsonPropertyName("unit")] public string Unit { get; set; } = "Units";
    [JsonPropertyName("avgUnitCostMinor")] public long? AvgUnitCostMinor { get; set; }

    [JsonIgnore] public double Percent => ReorderTarget > 0 ? Math.Min(100, (CurrentQty / ReorderTarget) * 100.0) : 100;
    [JsonIgnore] public string QtyLabel => $"{CurrentQty:N0} / {ReorderTarget:N0} {Unit}";
}

public sealed class WaitingTaskItem
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("type")] public string Type { get; set; } = "";
    [JsonPropertyName("title")] public string Title { get; set; } = "";
    [JsonPropertyName("subtitle")] public string Subtitle { get; set; } = "";
    [JsonPropertyName("referenceCode")] public string ReferenceCode { get; set; } = "";
    [JsonPropertyName("amountLabel")] public string? AmountLabel { get; set; }
    [JsonPropertyName("status")] public string Status { get; set; } = "PENDING";
}

public sealed class PurchaseOrderLine
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("itemKind")] public string ItemKind { get; set; } = "MATERIAL";
    [JsonPropertyName("itemId")] public string ItemId { get; set; } = "";
    [JsonPropertyName("variantId")] public string? VariantId { get; set; }
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("unit")] public string Unit { get; set; } = "";
    [JsonPropertyName("qtyOrdered")] public double QtyOrdered { get; set; }
    [JsonPropertyName("qtyReceived")] public double QtyReceived { get; set; }
    [JsonPropertyName("unitCostMinor")] public long UnitCostMinor { get; set; }
}

public sealed class PurchaseOrder
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("poNumber")] public string PoNumber { get; set; } = "";
    [JsonPropertyName("supplierId")] public string SupplierId { get; set; } = "";
    [JsonPropertyName("supplierName")] public string SupplierName { get; set; } = "";
    [JsonPropertyName("status")] public string Status { get; set; } = "DRAFT";
    [JsonPropertyName("lines")] public List<PurchaseOrderLine> Lines { get; set; } = new();
    [JsonPropertyName("totalMinor")] public long TotalMinor { get; set; }
    [JsonPropertyName("receivedValueMinor")] public long ReceivedValueMinor { get; set; }
    [JsonPropertyName("expectedDate")] public string? ExpectedDate { get; set; }
    [JsonPropertyName("notes")] public string? Notes { get; set; }
    [JsonPropertyName("createdAt")] public string CreatedAt { get; set; } = "";
    [JsonPropertyName("createdBy")] public string CreatedBy { get; set; } = "";

    [JsonIgnore] public string TotalLabel => $"PKR {(TotalMinor / 100.0):N0}";
    [JsonIgnore] public string ShortDate => DateTimeOffset.TryParse(CreatedAt, out var dt) ? dt.ToLocalTime().ToString("dd MMM yyyy") : CreatedAt;
}

public sealed class GoodsReceipt
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("grnNumber")] public string GrnNumber { get; set; } = "";
    [JsonPropertyName("poNumber")] public string PoNumber { get; set; } = "";
    [JsonPropertyName("supplierName")] public string SupplierName { get; set; } = "";
    [JsonPropertyName("receivedAt")] public string ReceivedAt { get; set; } = "";
    [JsonPropertyName("receivedBy")] public string ReceivedBy { get; set; } = "";
    [JsonPropertyName("totalMinor")] public long TotalMinor { get; set; }
    [JsonIgnore] public string TotalLabel => $"PKR {(TotalMinor / 100.0):N0}";
}

public sealed class SupplierSummary
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("name")] public string Name { get; set; } = "";
    [JsonPropertyName("phone")] public string Phone { get; set; } = "";
    [JsonPropertyName("ntnOrCnic")] public string NtnOrCnic { get; set; } = "";
    [JsonPropertyName("balanceMinor")] public long? BalanceMinor { get; set; }
    [JsonIgnore] public string BalanceLabel => BalanceMinor.HasValue ? $"PKR {(BalanceMinor.Value / 100.0):N0}" : "Hidden";
}

public sealed class PurchasingView
{
    [JsonPropertyName("purchaseOrders")] public List<PurchaseOrder> PurchaseOrders { get; set; } = new();
    [JsonPropertyName("goodsReceipts")] public List<GoodsReceipt> GoodsReceipts { get; set; } = new();
    [JsonPropertyName("suppliers")] public List<SupplierSummary> Suppliers { get; set; } = new();
}

public sealed class ImmutableAuditLog
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("timestamp")] public string Timestamp { get; set; } = "";
    [JsonPropertyName("actorName")] public string ActorName { get; set; } = "";
    [JsonPropertyName("actorRole")] public string ActorRole { get; set; } = "";
    [JsonPropertyName("module")] public string Module { get; set; } = "";
    [JsonPropertyName("action")] public string Action { get; set; } = "";
    [JsonPropertyName("entityType")] public string EntityType { get; set; } = "";
    [JsonPropertyName("summary")] public string Summary { get; set; } = "";
    [JsonIgnore] public string ShortDate => DateTimeOffset.TryParse(Timestamp, out var dt) ? dt.ToLocalTime().ToString("dd MMM HH:mm") : Timestamp;
}

public sealed class SessionAuditLog
{
    [JsonPropertyName("id")] public string Id { get; set; } = "";
    [JsonPropertyName("timestamp")] public string Timestamp { get; set; } = "";
    [JsonPropertyName("event")] public string Event { get; set; } = "";
    [JsonPropertyName("userName")] public string UserName { get; set; } = "";
    [JsonPropertyName("userRole")] public string UserRole { get; set; } = "";
    [JsonPropertyName("details")] public string Details { get; set; } = "";
}

public sealed class WorkspaceState
{
    [JsonPropertyName("authenticated")] public bool? Authenticated { get; set; }
    [JsonPropertyName("tenant")] public TenantOrganization? Tenant { get; set; }
    [JsonPropertyName("praConfig")] public PRAConfig? PraConfig { get; set; }
    [JsonPropertyName("products")] public List<Product> Products { get; set; } = new();
    [JsonPropertyName("orders")] public List<Order> Orders { get; set; } = new();
    [JsonPropertyName("erpInvoices")] public List<ErpInvoice> ErpInvoices { get; set; } = new();
    [JsonPropertyName("parties")] public List<PartyAccount> Parties { get; set; } = new();
    [JsonPropertyName("ledger")] public List<LedgerEntry> Ledger { get; set; } = new();
    [JsonPropertyName("users")] public List<UserProfile> Users { get; set; } = new();
    [JsonPropertyName("sessionAuditLogs")] public List<SessionAuditLog> SessionAuditLogs { get; set; } = new();
    [JsonPropertyName("immutableAuditLogs")] public List<ImmutableAuditLog> ImmutableAuditLogs { get; set; } = new();
    [JsonPropertyName("cashierShifts")] public List<CashierShift> CashierShifts { get; set; } = new();
    [JsonPropertyName("fiscalPeriods")] public List<FiscalPeriod> FiscalPeriods { get; set; } = new();
    [JsonPropertyName("purchaseOrders")] public List<PurchaseOrder> PurchaseOrders { get; set; } = new();
    [JsonPropertyName("goodsReceipts")] public List<GoodsReceipt> GoodsReceipts { get; set; } = new();
    [JsonPropertyName("waitingTasks")] public List<WaitingTaskItem> WaitingTasks { get; set; } = new();
    [JsonPropertyName("stockMonitor")] public List<StockLevelMonitorItem> StockMonitor { get; set; } = new();
    [JsonPropertyName("restaurantTables")] public List<string> RestaurantTables { get; set; } = new();
    [JsonPropertyName("servers")] public List<string> Servers { get; set; } = new();
}

public sealed class SummaryBucket
{
    [JsonPropertyName("count")] public long Count { get; set; }
    [JsonPropertyName("revenueMinor")] public long RevenueMinor { get; set; }
}

public sealed class SummaryRanges
{
    [JsonPropertyName("today")] public SummaryBucket? Today { get; set; }
    [JsonPropertyName("week")] public SummaryBucket? Week { get; set; }
    [JsonPropertyName("month")] public SummaryBucket? Month { get; set; }
    [JsonPropertyName("quarter")] public SummaryBucket? Quarter { get; set; }
}

public sealed class OrdersSummary
{
    [JsonPropertyName("count")] public long Count { get; set; }
    [JsonPropertyName("revenueMinor")] public long RevenueMinor { get; set; }
    [JsonPropertyName("taxMinor")] public long TaxMinor { get; set; }
    [JsonPropertyName("monthlyRevenueMinor")] public List<long> MonthlyRevenueMinor { get; set; } = new();
    [JsonPropertyName("ranges")] public SummaryRanges? Ranges { get; set; }
}

public sealed class TenantSummary
{
    [JsonPropertyName("orders")] public OrdersSummary? Orders { get; set; }
    [JsonPropertyName("ledgerCount")] public long LedgerCount { get; set; }
    [JsonPropertyName("auditCount")] public long AuditCount { get; set; }
    [JsonPropertyName("year")] public int Year { get; set; }
    [JsonPropertyName("timeZone")] public string TimeZone { get; set; } = "Asia/Karachi";
}

public sealed class JournalPage<T>
{
    [JsonPropertyName("items")] public List<T> Items { get; set; } = new();
    [JsonPropertyName("nextCursor")] public string? NextCursor { get; set; }
}

public sealed class UsersSessionsResponse
{
    [JsonPropertyName("sessionCounts")] public Dictionary<string, int> SessionCounts { get; set; } = new();
}

public sealed class QueuedOfflineOrder
{
    public long RowId { get; set; }
    public string TenantId { get; set; } = "";
    public string UserId { get; set; } = "";
    public string IdempotencyKey { get; set; } = "";
    public string PayloadJson { get; set; } = "";
    public string Summary { get; set; } = "";
    public double EstimatedTotalPkr { get; set; }
    public string CreatedAt { get; set; } = "";
    public string Status { get; set; } = "PENDING";
    public string? LastError { get; set; }

    public string TotalLabel => $"PKR {EstimatedTotalPkr:N0}";
}
