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
export interface Shift {
  id: string; branchId: string; openingFloat: number; status: string
  openedAt: string; closedAt: string | null; expectedCash: number | null; declaredCash: number | null; difference: number | null
}
export interface SaleSummary {
  id: string; number: string; channel: string; grandTotal: number; costTotal: number; grossProfit: number; postedAt: string
}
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

export const money = (n: number) => n.toLocaleString(undefined, { minimumFractionDigits: 2, maximumFractionDigits: 2 })
