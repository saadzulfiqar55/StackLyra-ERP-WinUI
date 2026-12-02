# StackLyra ERP — Windows Native (WinUI 3)

A native Windows 11 desktop client for **StackLyra ERP**, built with **WinUI 3**, **Windows App SDK**, and **C# / .NET 10**. Designed using Microsoft's **Fluent 2** design system with true Mica transparency, local SQLite offline-first POS resilience, and direct ESC/POS thermal receipt generation — sharing the same multi-tenant SaaS API and Supabase PostgreSQL database as the StackLyra Web and Android apps.

---

## Architecture

```text
  StackLyra Web ERP (Next.js)     ──┐
  StackLyra Windows (WinUI 3)     ──┼──► StackLyra SaaS API (app.stacklyra.com/api/*) ──► Supabase PostgreSQL
  StackLyra Android (Compose)     ──┘
```

- **True Native Frontend:** Pure XAML + DirectX GPU rendering with Windows 11 `MicaBackdrop`, native `TitleBar`, `NavigationView`, `CommandBar`, `SelectorBar`, `AutoSuggestBox`, `PersonPicture`, `InfoBadge`, and Windows Settings–style `Expander` cards (no browser / WebView / Electron).
- **Shared Multi-Tenant SaaS Backend:** Authenticates with the same workspace slug, user credentials (password or staff PIN), RBAC permissions (`ADMIN`, `MANAGER`, `CASHIER`), PRA tax rules, atomic document counters, and double-entry accounting ledger.
- **Secure Session Storage:** Persists sessions via **Windows Credential Vault** (`PasswordVault`) and automatically handles `401` revocations when signed out remotely from the Web ERP.
- **Offline-First Counter POS:** Local tenant-scoped SQLite database (`%LocalAppData%\StackLyraERP\stacklyra_offline.db`, WAL mode) caches workspace state and queues offline sales in an idempotent outbox (`idempotencyKey`) for duplicate-free replay when connectivity returns.
- **Thermal Receipt & KOT Engine:** Formats 80mm receipts and Kitchen Order Tickets (KOT) and generates raw ESC/POS byte streams (including RJ11 cash drawer kick).

---

## ERP Modules Included

| Module | Capabilities |
|---|---|
| **Dashboard** | Live SQL-computed KPIs (`/api/summary`), 12-month revenue chart, active shift status, recent orders, 1-click material restock, waiting approvals |
| **POS Terminal** | Dine-In (tables & servers), Takeaway, Delivery, Retail Counter + USB barcode Enter-to-add, variant picker, Cash/Card/Split/Khata checkout, PRA tax calculation, shift open/reconcile/Z-report, offline SQLite fallback, receipt & KOT preview/export |
| **Sales & Orders** | Cursor-paginated order history (`/api/orders`), search by invoice/PRA/customer, receipt inspection & reprint |
| **Inventory** | Product catalog CRUD & soft-archive, Material Stock Monitor with `-1` / `+5` / Fill Target controls |
| **Purchasing** | Purchase Orders (PO), Goods Received Notes (GRN), and Suppliers directory |
| **Invoices** | B2B / Customer ERP invoice creation and RBAC-gated voiding |
| **Accounting & Khata** | Party Khata balances, immutable double-entry ledger vouchers, and fiscal period lock/unlock |
| **People & HR** | Tenant staff roster, RBAC roles, and active multi-device session counts |
| **Reports & Audit** | All-time & period financial summaries plus tamper-evident immutable audit trail |
| **Settings & About** | Light / Dark / System theme, offline SQLite outbox manager, PRA e-IMS tax & branding settings, Dine-In tables & servers management |

---

## Prerequisites

- **Windows 10 (1809+)** or **Windows 11** (recommended for Mica & Segoe Fluent Icons)
- **Visual Studio 2022 / 2026** with the **Windows application development** workload (Windows App SDK C# templates)
- **.NET 10 SDK** (or newer SDK targeting `net10.0-windows10.0.26100.0`)
- **Windows 11 SDK (`10.0.26100.0`)**
- Windows **Developer Mode** enabled (*Settings → System → For developers*)

---

## Getting Started

1. Open `StackLyra ERP WinUI.slnx` in Visual Studio.
2. Select platform **`x64`** (or `ARM64` on Windows on ARM).
3. Press **F5** to build and launch.

Or build from the CLI:

```powershell
dotnet build "StackLyra ERP WinUI.csproj" -p:Platform=x64
```

---

## Changing the API Endpoint

The API base URL is configured in a single place in [`Services/AppConfig.cs`](Services/AppConfig.cs):

```csharp
public static class AppConfig
{
    public const string ApiBaseUrl = "https://app.stacklyra.com";
    public const string AppVersion = "0.5.0";
}
```

To test against a local StackLyra ERP backend, change `ApiBaseUrl` to `"http://localhost:3000"` and rebuild.

---

## Project Structure

```text
StackLyra ERP WinUI/
├── Assets/                 # Multi-res StackLyra AppIcon.ico & MSIX PNG tiles
├── Controls/               # StackLyraLogoMark (native XAML vector brand icon)
├── Models/                 # ErpModels.cs (SaaS DTOs & domain models)
├── Services/
│   ├── AppConfig.cs        # Central API endpoint & app version
│   ├── AppSessionStore.cs  # Active tenant session, RBAC matrix & sync state
│   ├── OfflineStoreService.cs   # Tenant-scoped SQLite cache & POS outbox
│   ├── StackLyraApiClient.cs    # Cookie-backed HTTP client + Credential Vault
│   ├── ThemeHelper.cs      # Fluent 2 ThemeResource brush lookup
│   └── ThermalReceiptService.cs # 80mm Receipt / KOT & ESC/POS byte builder
├── Theme/                  # StackLyraTheme.xaml (Windows 11 Fluent 2 styles)
└── Views/                  # SignInPage, ShellPage, and all 10 ERP module pages
```
