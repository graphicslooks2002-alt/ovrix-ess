export interface Branch { id: string; code: string; name: string }
export interface Warehouse { id: string; code: string; name: string; branchId: string; allowNegativeStock: boolean }
export interface Item {
  id: string; sku: string; nameEn: string; nameUr: string; type: string
  sellingPrice: number; standardCost: number; latestCost: number; taxRatePct: number; uom: string
}
export interface Costing {
  id: string; sku: string; nameEn: string; sellingPrice: number; unitCost: number
  recipeVersion: number | null; grossProfit: number; marginPct: number; breakEvenPrice: number; taxRatePct: number
}
export interface Balance { itemId: string; sku: string; nameEn: string; balance: number; uom: string }
export interface BatchRow { sku: string; item: string; batchNo: string | null; expiryDate: string | null; qty: number; uom: string; status: string }
export interface Shift {
  id: string; branchId: string; openingFloat: number; status: string
  openedAt: string; closedAt: string | null; expectedCash: number | null; declaredCash: number | null; difference: number | null
}
export interface SaleSummary {
  id: string; number: string; channel: string; status: string; grandTotal: number; costTotal: number; grossProfit: number; postedAt: string
}
export interface AuditRow { id: string; at: string; user: string; action: string; entityType: string; summary: string }
export interface ProductionRow {
  id: string; number: string; item: string; status: string
  plannedQty: number; actualOutputQty: number; actualWastageQty: number; yieldPct: number
  standardUnitCost: number; actualUnitCost: number; costVariance: number; wipCost: number
  recipeVersion: number | null; batchNo: string | null; expiryDate: string | null; quality: string; plannedDate: string
}
export interface TaxRuleRow {
  id: string; name: string; type: string; docType: string; itemTaxGroup: string | null
  region: string | null; partyCategory: string | null; rate: number; isInclusive: boolean; isRecoverable: boolean
  effectiveFrom: string; effectiveTo: string | null; priority: number; version: number; isActive: boolean
}
export interface AccountRow { id: string; code: string; name: string; type: string }
export interface VoucherRow { id: string; number: string; type: string; date: string; amount: number; debitAccountCode: string; creditAccountCode: string; memo: string }
export interface TrialBalance {
  rows: { code: string; name: string; type: string; debit: number; credit: number }[]
  totalDebit: number; totalCredit: number
}
export interface AccountAmount { code: string; name: string; amount: number }
export interface ProfitLoss {
  income: AccountAmount[]; expense: AccountAmount[]
  totalIncome: number; totalExpense: number; netProfit: number
}
export interface BalanceSheet {
  assets: AccountAmount[]; liabilities: AccountAmount[]; equity: AccountAmount[]
  retainedResult: number; totalAssets: number; totalLiabilitiesAndEquity: number; balanced: boolean
}
export interface Journal {
  id: string; number: string; entryDate: string; memo: string; documentType: string
  lines: { account: string; debit: number; credit: number }[]
}

export interface Supplier { id: string; code: string; name: string; phone: string; paymentTermsDays: number; taxRatePct: number }
export interface PoSummary { id: string; number: string; supplier: string; status: string; grandTotal: number; orderDate: string }
export interface PoLine { id: string; itemId: string; item: string; qty: number; unitCost: number; taxRatePct: number; receivedQty: number; lineTotal: number }
export interface PoDetail {
  id: string; number: string; supplier: string; supplierId: string; status: string; warehouseId: string
  subTotal: number; taxTotal: number; grandTotal: number; orderDate: string; lines: PoLine[]
}
export interface Receipt { id: string; number: string; status: string; receiptDate: string }
export interface SupplierLedger { invoiced: number; paid: number; outstanding: number }

export const money = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
