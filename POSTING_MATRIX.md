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
| 1005 | Petty Cash                 | Asset     | Debit  |
| 1010 | Bank                       | Asset     | Debit  |
| 1100 | Accounts Receivable        | Asset     | Debit  |
| 1200 | Inventory                  | Asset     | Debit  |
| 1250 | Work in Progress (WIP)     | Asset     | Debit  |
| 1300 | Input Tax (recoverable)    | Asset     | Debit  |
| 2000 | Accounts Payable           | Liability | Credit |
| 2050 | Goods Received Not Invoiced| Liability | Credit |
| 2100 | Output Tax Payable         | Liability | Credit |
| 3000 | Opening Balance Equity     | Equity    | Credit |
| 3100 | Owner's Capital            | Equity    | Credit |
| 4000 | Sales Revenue              | Income    | Credit |
| 5000 | Cost of Goods Sold         | Expense   | Debit  |
| 5100 | Wastage Expense            | Expense   | Debit  |
| 5200 | Inventory Adjustment       | Expense   | Debit  |
| 5300 | Purchase Price Variance    | Expense   | Debit  |
| 5400 | Operating Expense          | Expense   | Debit  |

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

### 2. Quick Goods Received without PO (`StockMovement` type `GrnReceipt`, Inventory page)
Ad-hoc receipt on credit, no purchase order. Value = qty × unit cost.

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

## Purchasing chain (blueprint §11) — three-way match

Controlled flow: **Purchase Requisition → PO (approved) → GRN → Supplier Invoice (3-way match) → Payment.**
A GRN receives goods before the invoice arrives, so it credits a **GRNI clearing** account, not AP.
The invoice clears GRNI and raises the real payable; any rate difference vs PO goes to **Price Variance**.

### 6. Goods Receipt against PO (`GoodsReceipt` posted)
Value = received qty × PO unit cost. Also raises stock (`StockMovement` GrnReceipt) and refreshes item latest cost.
```
Dr 1200 Inventory           recvQty × poCost
   Cr 2050 GRNI                 recvQty × poCost
```

### 7. Supplier Invoice, three-way matched (`SupplierInvoice` posted)
Compares PO vs GRN vs invoice within tolerance (default 2%); a breach needs an authorised exception (§11.2).
`invGoods` = invoice qty × invoice cost, `poGoods` = matched qty × PO cost, `tax` = invoice tax.
```
Dr 2050 GRNI                poGoods
Dr 1300 Input Tax           tax
Dr 5300 Price Variance      (invGoods − poGoods)      -- if invoice dearer; negative posts as credit
   Cr 2000 Accounts Payable     invGoods + tax
```

### 8. Supplier Payment (`SupplierPayment`)
```
Dr 2000 Accounts Payable    amount
   Cr 1000 Cash / 1010 Bank     amount
```

## Sale reversal / void (blueprint §8.3)

### 9. Void or full return of a posted sale (`SaleOrder` reversed)
Posted docs are immutable, so a reversal posts the mirror of event #1 (swap every Dr/Cr) and puts stock
back via `CustomerReturn` movements. The reversing journal links to the original via `ReversesEntryId`.
```
Dr 4000 Sales Revenue        netSale        (mirror of the sale)
Dr 2100 Output Tax Payable   taxTotal
   Cr 1000 Cash on Hand          grandTotal
Dr 1200 Inventory            costTotal
   Cr 5000 Cost of Goods Sold    costTotal
```

## Vouchers (blueprint §14.2)

### 10. Cash / bank / journal voucher (`Voucher`)
One balanced journal for the amount. The cash/bank leg is fixed by voucher type; the counter account is chosen.
| Type | Debit | Credit |
|------|-------|--------|
| Cash Receipt | 1000 Cash | counter |
| Cash Payment | counter | 1000 Cash |
| Bank Receipt | 1010 Bank | counter |
| Bank Payment | counter | 1010 Bank |
| Journal | debit account | credit account |

## Production / Central Kitchen (blueprint §12)

Materials are issued into **WIP**, then the finished/semi-finished output is received out of WIP.
Output is valued at **actual batch cost** (total WIP ÷ actual output), so WIP nets to zero on
completion and no plug is needed. Yield and cost variance vs the standard recipe are computed and
stored on the production order for reporting (§12.4).

### 11. Material issue to a production order (`ProductionOrder` released)
Materials are picked FEFO; each issue writes a `ProductionIssue` movement per batch.
```
Dr 1250 Work in Progress    Σ(issued qty × batch cost)
   Cr 1200 Inventory            Σ(issued qty × batch cost)
```

### 12. Production receipt / batch completion (`ProductionOrder` completed)
Output is received with its own batch number, manufacture date and expiry (feeds FEFO).
```
Dr 1200 Inventory           wipTotal        (= actual output qty × actual unit cost)
   Cr 1250 Work in Progress     wipTotal
```
Actual unit cost = wipTotal ÷ actual output qty. A low yield therefore raises the unit cost of the
batch rather than hiding a loss — the yield variance is reported on the order.

## Controls (§15.4)
- Journal will not save unless `Σ debit = Σ credit`.
- Posted `JournalEntry` / `JournalLine` are never edited or deleted — reverse + re-post.
- Every journal carries source `DocumentType` + `DocumentId` for drill-down.
- Financial statements derive from journal lines, never from overwritten totals.

## Reports
- **Trial Balance** — Σ debit / Σ credit per account; totals must match.
- **Profit & Loss** — Income accounts − Expense accounts = net profit.
- **Balance Sheet** — Assets = Liabilities + Equity + retained (P&L) result.
