import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type SaleSummary } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2.5 text-xs uppercase text-gray-500'
const td = 'px-3 py-2.5 border-t border-gray-200 text-sm'

export default function Sales() {
  const [rows, setRows] = useState<SaleSummary[]>([])
  useEffect(() => { void api.get<SaleSummary[]>('/api/sales').then(setRows) }, [])

  const totalSales = rows.reduce((s, r) => s + r.grandTotal, 0)
  const totalProfit = rows.reduce((s, r) => s + r.grossProfit, 0)

  const Stat = ({ k, v }: { k: string; v: React.ReactNode }) => (
    <div className="bg-white px-5 py-3.5 rounded-xl shadow-sm flex-1">
      <span className="text-gray-500 text-[13px] block">{k}</span>
      <b className="text-2xl text-brand">{v}</b>
    </div>
  )

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Sales</h2>
      <div className="flex gap-4 mb-5">
        <Stat k="Orders" v={rows.length} />
        <Stat k="Gross sales" v={money(totalSales)} />
        <Stat k="Gross profit" v={money(totalProfit)} />
      </div>
      <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
        <thead><tr>
          <th className={th}>Number</th><th className={th}>Channel</th>
          <th className={`${th} text-right`}>Total</th><th className={`${th} text-right`}>Cost</th>
          <th className={`${th} text-right`}>Profit</th><th className={th}>Posted</th>
        </tr></thead>
        <tbody>
          {rows.map(r => (
            <tr key={r.id}>
              <td className={td}>{r.number}</td><td className={td}>{r.channel}</td>
              <td className={`${td} text-right`}>{money(r.grandTotal)}</td>
              <td className={`${td} text-right`}>{money(r.costTotal)}</td>
              <td className={`${td} text-right text-emerald-700 font-semibold`}>{money(r.grossProfit)}</td>
              <td className={td}>{new Date(r.postedAt).toLocaleString()}</td>
            </tr>
          ))}
          {rows.length === 0 && <tr><td colSpan={6} className={`${td} text-gray-500`}>No sales yet — post one from POS.</td></tr>}
        </tbody>
      </table>
    </div>
  )
}
