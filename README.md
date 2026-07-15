# Ovrix ESS — Food Industry ERP (MVP Slice)

A modular-monolith ERP for restaurants / bakeries / central kitchens, built from the
*Food Industry Comprehensive Software Requirements* and *Complete Technical Blueprint*.

This repository is the **first runnable vertical slice**: Foundation + Recipe/Costing +
Inventory + POS. It proves the blueprint's core business outcome — *selecting/selling a
product computes its true cost and profit from a locked recipe, and automatically consumes
stock through an immutable ledger*.

> Full ERP scope (purchasing, production, tax engine, full accounting, offline POS sync,
> multi-branch consolidation, dashboards) is ~140–220 person-months per the blueprint and is
> **not** built here. See [Roadmap](#roadmap).

---

## Tech stack (matches blueprint §3, §27)

| Layer            | Tech                                   | Notes |
|------------------|----------------------------------------|-------|
| Backend          | C# / ASP.NET Core on **.NET 10 LTS**   | Modular monolith, controllers |
| ORM              | EF Core 10                             | Provider-swappable |
| Database (dev)   | **SQLite** (`ovrix.db`, auto-created)  | Zero install |
| Database (prod)  | **PostgreSQL** (Npgsql, config swap)   | System of record |
| Frontend         | **React 19 + TypeScript + Vite**       | Tailwind CSS v4 |
| Auth             | JWT bearer, PBKDF2 password hashing    | Role-based |

---

## Prerequisites

- .NET SDK 10 (`dotnet --version` → 10.x)
- Node.js 20+ (`node --version`)

Already verified on this machine: dotnet 10.0.301, node v22.15.

---

## Run locally

### One command (Windows)
```powershell
./run.ps1
```
Opens two windows (API + web). Then browse **http://localhost:5173**.

### Manual (two terminals)
```powershell
# Terminal 1 — backend  (http://localhost:5159)
cd src/Ovrix.Api
dotnet run --launch-profile http

# Terminal 2 — frontend (http://localhost:5173)
cd src/ovrix-web
npm install    # first time only
npm run dev
```

The database is created and **seeded automatically** on first backend start
(`ovrix.db` in `src/Ovrix.Api`).

### Seed logins
| User      | Password    | Role    |
|-----------|-------------|---------|
| `admin`   | `admin123`  | Admin   |
| `cashier` | `cashier123`| Cashier |

### Seeded demo data
- Org → Company → **Main Branch** → **Main Store** warehouse (no negative stock).
- Raw materials: Flour, Cheese, Pizza Sauce; Packaging: Pizza Box.
- **Margherita Pizza (M)** — finished product, **locked recipe v1**, made to order (a sale explodes the recipe).
- **Chocolate Cake** — finished product, **make-to-stock**: produced in batches via Production, then sold from finished stock.
- **Cola** — resale item (no recipe).
- Tax rules: standard 16%, zero-rated, exempt (sales) + standard input tax (purchase).
- Opening stock loaded via ledger movements.

---

## What it demonstrates (blueprint acceptance criteria)

| # | Area | Where |
|---|------|-------|
| 1 | **Recipe locking** — product shows true cost/profit from locked recipe | `Products & Costing` page · `GET /api/catalog/items/{id}/costing` |
| 2 | **Auto stock consumption** — sale explodes recipe, deducts components | `POST /api/sales` → `SalePostingService` |
| 5 | **Cash control** — shift open / blind close / difference | POS shift · `SalesController` |
| 6 | **Complete accounting** — auto double-entry → TB / P&L / Balance Sheet | `Accounting` page · `AccountingService` |
| — | **Purchasing chain** — PO → GRN → invoice **three-way match** → payment | `Purchasing` page · `PurchasingService` |
| 8 | **Audit trail** — immutable log of login, post, reverse, discount, voucher | `Audit` page · `AuditService` |
| — | **Void / return** — reverse a posted sale (stock + journal rolled back) | `Sales` page · `SalePostingService.ReverseAsync` |
| — | **Vouchers** — Cash/Bank Receipt & Payment, Journal → GL | `Vouchers` page · `VoucherService` |
| 4 | **Batch/expiry FEFO** — sales consume earliest-expiry batch, expired blocked | `Inventory` page · `StockService.AllocateFefoAsync` |
| 3 | **Tax engine** — configurable effective-dated rules; old txns keep their rule version | `Tax` page · `TaxEngine` |
| — | **Production** — plan → issue to WIP → actual output, yield + cost variance | `Production` page · `ProductionService` |
| — | **Immutable stock ledger** — balances derived from movements | `Inventory` page · `StockMovement` |
| — | **Immutable journal ledger** — every doc posts balanced Dr/Cr | `JournalEntry` · [POSTING_MATRIX.md](POSTING_MATRIX.md) |
| — | **Sale-time cost snapshot** — profit frozen at sale | `SaleLine.UnitCostSnapshot` |

**Try it:** log in → POS → *Open shift* → tap Pizza + Cola → *Post sale*.
Check **Inventory** (flour/cheese/sauce/box/cola all dropped by recipe qty) and **Sales**
(cost + gross profit recorded).

Worked example (seed): pizza unit cost = flour 0.25kg×1.05×150 + cheese 0.15×1.03×900 +
sauce 0.08×1.02×400 + box 25 = **236.065**; sell 950 → margin **75.15%**.

**Purchasing flow:** Purchasing → New PO (supplier *Fresh Foods*, add flour) → Open → *Approve*
→ *Receive goods* (stock rises, books to GRNI) → *Post invoice* (three-way match → AP) → *Pay
outstanding*. Tick the exception box to authorise a rate/qty tolerance breach. Every step posts
balanced journals — watch the **Accounting** tab stay balanced.

---

## Switch to PostgreSQL

1. Install PostgreSQL, create a `ovrix` database.
2. Edit `src/Ovrix.Api/appsettings.json`:
   ```json
   "Database": { "Provider": "Postgres" },
   "ConnectionStrings": {
     "Postgres": "Host=localhost;Port=5432;Database=ovrix;Username=postgres;Password=YOURPASS"
   }
   ```
3. Restart the API. Migrations were authored on SQLite; regenerate them for Postgres
   (`dotnet ef migrations add InitPg`) before first run against Postgres.

No code changes — `Program.cs` picks the provider from config.

---

## Project layout

```
Ovrix.sln
POSTING_MATRIX.md            Accounting design: each event → Dr/Cr (blueprint §15.5)
src/
  Ovrix.Api/                 ASP.NET Core backend
    Domain/                  Entities (Common, Foundation, Catalog, Inventory, Sales, Accounting, Purchasing, Audit, Vouchers)
    Data/                    AppDbContext, DbSeeder, Migrations/
    Services/                Costing, Stock, SalePosting, Accounting, Purchasing, Audit, Voucher
    Controllers/             Auth, Org, Catalog, Inventory, Sales, Accounting, Purchasing, Audit, Voucher
    Security/                PasswordHasher, JwtService
    Program.cs               DI, provider swap, JWT, CORS, migrate + seed on startup
  ovrix-web/                 React + TS + Vite + Tailwind
    src/pages/               Login, Pos, Products, Inventory, Sales, Accounting, Purchasing, Vouchers, Audit
    src/api.ts, auth.tsx     Fetch wrapper + auth context
```

## API quick reference

```
POST /api/auth/login
GET  /api/org/branches | /api/org/warehouses?branchId=
GET  /api/catalog/items?sellable=true | ?type=
GET  /api/catalog/items/{id}/costing
POST /api/catalog/items | /api/catalog/recipes            (Admin/Manager)
GET  /api/catalog/items/{id}/recipe
GET  /api/inventory/balances?warehouseId=
GET  /api/inventory/batches?warehouseId=&nearDays=        (batch on-hand + FEFO status)
POST /api/inventory/adjust                                (Admin/Manager/StoreKeeper)
POST /api/sales/shifts/open | /api/sales/shifts/{id}/close
POST /api/sales | GET /api/sales | GET /api/sales/{id}
GET  /api/accounting/accounts | /api/accounting/journals
GET  /api/accounting/trial-balance | /api/accounting/profit-loss | /api/accounting/balance-sheet
GET  /api/purchasing/suppliers | POST /api/purchasing/suppliers
GET  /api/purchasing/suppliers/{id}/ledger
POST /api/purchasing/orders | POST /api/purchasing/orders/{id}/approve
GET  /api/purchasing/orders | /api/purchasing/orders/{id} | /api/purchasing/orders/{id}/receipts
POST /api/purchasing/grn            (post GRN → stock + GRNI)
POST /api/purchasing/invoices       (three-way match → AP)
POST /api/purchasing/payments       (pay supplier → clears AP)
POST /api/sales/{id}/reverse        (void / full return; manager)
GET  /api/vouchers | POST /api/vouchers          (cash/bank/journal → GL)
GET  /api/audit?action=&take=       (immutable audit trail; Admin/Manager)
GET  /api/tax/rules | POST /api/tax/rules        (new effective-dated rule version; Admin)
GET  /api/tax/resolve?taxGroup=&docType=&date=   (preview which rule applies)
GET  /api/production/orders | POST /api/production/orders
POST /api/production/orders/{id}/release         (issue materials FEFO -> WIP)
POST /api/production/orders/{id}/complete        (actual output -> batch receipt + variance)
```

---

## Roadmap
Aligned to blueprint delivery phases (§23). Built = ✅.

- ✅ Foundation: org/branch/warehouse, users, RBAC, JWT
- ✅ Catalog: items, UOM, versioned/locked recipes, costing engine
- ✅ Inventory: immutable ledger, balances, GRN/adjust, negative-stock guard
- ✅ POS: channels, cart, tax, cost+profit snapshot, cash shift
- ✅ Accounting: Chart of Accounts, posting matrix, immutable double-entry GL, Trial Balance, P&L, Balance Sheet
- ✅ Purchasing: supplier, PO → GRN (GRNI clearing) → supplier invoice **three-way match** → payment; auto GL + price variance
- ✅ Controls: immutable **audit trail**, sale **void/return** (reversing entries), **discount approval** limit, cash/bank/journal **vouchers**
- ✅ Batch/expiry: batch-tagged stock ledger, **FEFO** consumption, expired-batch block, near-expiry status
- ✅ Tax engine: configurable effective-dated rules by doc/tax-group/branch/region/party, inclusive or exclusive, recoverable flag, rule-version snapshot on every sale line
- ⬜ Purchasing depth: RFQ / rate comparison, landed cost allocation, supplier scorecard
- ✅ Production / central kitchen: production orders, FEFO material issue into WIP, actual batch cost, yield + cost variance, batch/expiry output, make-to-stock vs make-to-order items
- ⬜ Tax depth: withholding certificates, tax ledgers/returns, government portal adapter
- ⬜ Accounting depth: AP/AR sub-ledgers, period close, fixed assets, consolidation
- ⬜ Offline-first POS (SQLite) + sync dashboard
- ⬜ Dashboards, alerts, BI, multi-branch consolidation

## Known gaps (MVP shortcuts)
- No maker-checker separation yet; same user can approve a PO they created.
- Purchasing has three-way match but no RFQ/rate comparison, landed-cost allocation or supplier scorecard.
- Sale reversal is full void only; partial line returns not yet supported.
- COGS on a sale is valued at the standard recipe cost, while the stock ledger relieves the actual batch cost — these can differ for produced/FEFO batches.
- Production covers plan → issue → receive; no material reservation, rework, or branch dispatch/receipt yet.
- Payment is cash-assumed on sales (posts to Cash); no split tender / customer AR persistence yet.
- Accounting has GL + statements + reversals but no period close yet.
- Tax engine covers sales; purchase invoices still take their rate from the PO line, and withholding/advance tax, tax ledgers and return reports are not built.
- JWT signing key in `appsettings.json` is a dev placeholder — move to a secret store.
- Transitive NuGet advisories on `Microsoft.OpenApi` / `SQLitePCLRaw` — bump before prod.
