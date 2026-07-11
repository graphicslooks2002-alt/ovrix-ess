# Accounting Posting Matrix (MVP)

Per blueprint §15.1 / §15.5 / §26: **every approved business event has a defined debit/credit
treatment before it is coded.** Posted journals are immutable; corrections are reversals (§15.4).
Debits must equal credits before a journal posts.

This matrix covers the events currently implemented (POS sale + inventory movements). It grows
as purchasing, production, tax and cash modules land.

## Chart of Accounts (seed)

| Code | Account                    | Type      | Normal |
|------|----------------------------|-----------|--------|
| 1000 | Cash on Hand               | Asset     | Debit  |
| 1010 | Bank                       | Asset     | Debit  |
| 1100 | Accounts Receivable        | Asset     | Debit  |
| 1200 | Inventory                  | Asset     | Debit  |
| 1300 | Input Tax (recoverable)    | Asset     | Debit  |
| 2000 | Accounts Payable           | Liability | Credit |
| 2100 | Output Tax Payable         | Liability | Credit |
| 3000 | Opening Balance Equity     | Equity    | Credit |
| 4000 | Sales Revenue              | Income    | Credit |
| 5000 | Cost of Goods Sold         | Expense   | Debit  |
| 5100 | Wastage Expense            | Expense   | Debit  |
| 5200 | Inventory Adjustment       | Expense   | Debit  |

Normal balance rule: Asset & Expense increase on **Debit**; Liability, Equity & Income increase on **Credit**.

## Event → journal

### 1. POS Cash Sale (`SaleOrder` posted)
Amount basis: net sale (excl tax) = subtotal − discount; output tax = sum(line tax); COGS = sum(line cost snapshot).

```
Dr 1000 Cash on Hand        grandTotal
   Cr 4000 Sales Revenue        netSale (subtotal - discount)
   Cr 2100 Output Tax Payable   taxTotal
Dr 5000 Cost of Goods Sold  costTotal
   Cr 1200 Inventory            costTotal
```
Two balanced blocks in one entry. Revenue recognised net of tax; inventory relieved at cost snapshot (§7.7).

### 2. Goods Received (`StockMovement` type `GrnReceipt`)
Assumed on credit (supplier payable). Value = qty × unit cost.

```
Dr 1200 Inventory           qty × unitCost
   Cr 2000 Accounts Payable     qty × unitCost
```
(Input tax handled once the configurable tax engine lands — §13.)

### 3. Opening Stock (`StockMovement` type `OpeningStock`)
```
Dr 1200 Inventory           qty × unitCost
   Cr 3000 Opening Balance Equity  qty × unitCost
```

### 4. Wastage / Damage / Expiry (`StockMovement` type `Wastage`)
```
Dr 5100 Wastage Expense     |qty| × unitCost
   Cr 1200 Inventory            |qty| × unitCost
```

### 5. Stock Adjustment (`StockMovement` type `Adjustment`)
Gain or loss vs book. Sign of qty decides direction.
```
increase:  Dr 1200 Inventory / Cr 5200 Inventory Adjustment
decrease:  Dr 5200 Inventory Adjustment / Cr 1200 Inventory
```

## Controls (§15.4)
- Journal will not save unless `Σ debit = Σ credit`.
- Posted `JournalEntry` / `JournalLine` are never edited or deleted — reverse + re-post.
- Every journal carries source `DocumentType` + `DocumentId` for drill-down.
- Financial statements derive from journal lines, never from overwritten totals.

## Reports
- **Trial Balance** — Σ debit / Σ credit per account; totals must match.
- **Profit & Loss** — Income accounts − Expense accounts = net profit.
- **Balance Sheet** — Assets = Liabilities + Equity + retained (P&L) result.
