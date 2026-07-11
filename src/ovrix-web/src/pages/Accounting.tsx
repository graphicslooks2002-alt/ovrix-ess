import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type TrialBalance, type ProfitLoss, type BalanceSheet, type Journal } from '../types'

const TABS = ['Trial Balance', 'Profit & Loss', 'Balance Sheet', 'Journals'] as const
type Tab = typeof TABS[number]

const th = 'bg-[#eef2f1] text-left px-3 py-2.5 text-xs uppercase text-gray-500'
const td = 'px-3 py-2.5 border-t border-gray-200 text-sm'
const card = 'bg-white rounded-xl overflow-hidden shadow-sm w-full border-collapse'

export default function Accounting() {
  const [tab, setTab] = useState<Tab>('Trial Balance')
  const [tb, setTb] = useState<TrialBalance | null>(null)
  const [pl, setPl] = useState<ProfitLoss | null>(null)
  const [bs, setBs] = useState<BalanceSheet | null>(null)
  const [jr, setJr] = useState<Journal[]>([])

  useEffect(() => {
    void api.get<TrialBalance>('/api/accounting/trial-balance').then(setTb)
    void api.get<ProfitLoss>('/api/accounting/profit-loss').then(setPl)
    void api.get<BalanceSheet>('/api/accounting/balance-sheet').then(setBs)
    void api.get<Journal[]>('/api/accounting/journals').then(setJr)
  }, [])

  const Section = ({ title, rows, total }: { title: string; rows: { code: string; name: string; amount: number }[]; total: number }) => (
    <div className="mb-5">
      <h4 className="font-semibold text-brand mb-2">{title}</h4>
      <table className={card}>
        <tbody>
          {rows.map(r => (
            <tr key={r.code}>
              <td className={`${td} w-20 text-gray-500`}>{r.code}</td>
              <td className={td}>{r.name}</td>
              <td className={`${td} text-right`}>{money(r.amount)}</td>
            </tr>
          ))}
          <tr className="font-bold"><td className={td} colSpan={2}>Total</td><td className={`${td} text-right`}>{money(total)}</td></tr>
        </tbody>
      </table>
    </div>
  )

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Accounting</h2>
      <div className="flex gap-1 mb-4 border-b border-gray-200">
        {TABS.map(t => (
          <button key={t} onClick={() => setTab(t)}
            className={`px-4 py-2 text-sm -mb-px border-b-2 ${tab === t ? 'border-brand text-brand font-semibold' : 'border-transparent text-gray-500'}`}>
            {t}
          </button>
        ))}
      </div>

      {tab === 'Trial Balance' && tb && (
        <table className={card}>
          <thead><tr><th className={th}>Code</th><th className={th}>Account</th><th className={th}>Type</th><th className={`${th} text-right`}>Debit</th><th className={`${th} text-right`}>Credit</th></tr></thead>
          <tbody>
            {tb.rows.map(r => (
              <tr key={r.code}>
                <td className={td}>{r.code}</td><td className={td}>{r.name}</td><td className={td}>{r.type}</td>
                <td className={`${td} text-right`}>{r.debit ? money(r.debit) : ''}</td>
                <td className={`${td} text-right`}>{r.credit ? money(r.credit) : ''}</td>
              </tr>
            ))}
            <tr className="font-bold">
              <td className={td} colSpan={3}>Totals {tb.totalDebit === tb.totalCredit ? '✓ balanced' : '✗ UNBALANCED'}</td>
              <td className={`${td} text-right`}>{money(tb.totalDebit)}</td>
              <td className={`${td} text-right`}>{money(tb.totalCredit)}</td>
            </tr>
          </tbody>
        </table>
      )}

      {tab === 'Profit & Loss' && pl && (
        <div>
          <Section title="Income" rows={pl.income} total={pl.totalIncome} />
          <Section title="Expenses" rows={pl.expense} total={pl.totalExpense} />
          <div className="bg-brand text-white rounded-xl px-5 py-4 flex justify-between text-lg font-bold">
            <span>Net profit</span><span>{money(pl.netProfit)}</span>
          </div>
        </div>
      )}

      {tab === 'Balance Sheet' && bs && (
        <div>
          <Section title="Assets" rows={bs.assets} total={bs.totalAssets} />
          <Section title="Liabilities" rows={bs.liabilities} total={bs.liabilities.reduce((s, x) => s + x.amount, 0)} />
          <Section title="Equity" rows={[...bs.equity, { code: '—', name: 'Retained result (net profit)', amount: bs.retainedResult }]}
            total={bs.equity.reduce((s, x) => s + x.amount, 0) + bs.retainedResult} />
          <div className={`rounded-xl px-5 py-4 flex justify-between text-lg font-bold text-white ${bs.balanced ? 'bg-brand' : 'bg-red-600'}`}>
            <span>Assets = Liabilities + Equity {bs.balanced ? '✓' : '✗'}</span>
            <span>{money(bs.totalAssets)} = {money(bs.totalLiabilitiesAndEquity)}</span>
          </div>
        </div>
      )}

      {tab === 'Journals' && (
        <div className="flex flex-col gap-3">
          {jr.map(j => (
            <div key={j.id} className="bg-white rounded-xl shadow-sm p-4">
              <div className="flex justify-between text-sm mb-2">
                <b>{j.number}</b>
                <span className="text-gray-500">{j.memo} · {new Date(j.entryDate).toLocaleString()}</span>
              </div>
              <table className="w-full text-sm">
                <tbody>
                  {j.lines.map((l, i) => (
                    <tr key={i}>
                      <td className="py-1">{l.account}</td>
                      <td className="py-1 text-right w-28">{l.debit ? money(l.debit) : ''}</td>
                      <td className="py-1 text-right w-28">{l.credit ? money(l.credit) : ''}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          ))}
          {jr.length === 0 && <div className="text-gray-500 text-sm">No journals yet.</div>}
        </div>
      )}
    </div>
  )
}
