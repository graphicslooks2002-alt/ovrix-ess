import { useEffect, useState } from 'react'
import { api } from '../api'
import { useAuth } from '../auth'
import { money, type SaleSummary } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2.5 text-xs uppercase text-gray-500'
const td = 'px-3 py-2.5 border-t border-gray-200 text-sm'

export default function Sales() {
  const { session } = useAuth()
  const isManager = session?.role === 'Admin' || session?.role === 'Manager'
  const [rows, setRows] = useState<SaleSummary[]>([])
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const load = () => api.get<SaleSummary[]>('/api/sales').then(setRows)
  useEffect(() => { void load() }, [])

  async function reverse(id: string, number: string) {
    setMsg(null); setErr(null)
    const reason = window.prompt(`Reason for reversing ${number}?`, 'customer return')
    if (reason === null) return
    try {
      await api.post(`/api/sales/${id}/reverse`, { reason })
      setMsg(`${number} reversed — stock and journals rolled back.`)
      await load()
    } catch (e) { setErr((e as Error).message) }
  }

  const posted = rows.filter(r => r.status === 'Posted')
  const totalSales = posted.reduce((s, r) => s + r.grandTotal, 0)
  const totalProfit = posted.reduce((s, r) => s + r.grossProfit, 0)

  const Stat = ({ k, v }: { k: string; v: React.ReactNode }) => (
    <div className="bg-white px-5 py-3.5 rounded-xl shadow-sm flex-1">
      <span className="text-gray-500 text-[13px] block">{k}</span><b className="text-2xl text-brand">{v}</b>
    </div>
  )

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Sales</h2>
      {msg && <div className="bg-emerald-50 text-emerald-700 px-3 py-2 rounded-md text-sm mb-3">{msg}</div>}
      {err && <div className="bg-red-50 text-red-700 px-3 py-2 rounded-md text-sm mb-3">{err}</div>}
      <div className="flex gap-4 mb-5">
        <Stat k="Posted orders" v={posted.length} />
        <Stat k="Gross sales" v={money(totalSales)} />
        <Stat k="Gross profit" v={money(totalProfit)} />
      </div>
      <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
        <thead><tr>
          <th className={th}>Number</th><th className={th}>Channel</th><th className={th}>Status</th>
          <th className={`${th} text-right`}>Total</th><th className={`${th} text-right`}>Profit</th>
          <th className={th}>Posted</th><th className={th}></th>
        </tr></thead>
        <tbody>
          {rows.map(r => (
            <tr key={r.id} className={r.status === 'Cancelled' ? 'opacity-50' : ''}>
              <td className={td}>{r.number}</td><td className={td}>{r.channel}</td>
              <td className={td}>
                <span className={`px-2 py-0.5 rounded-full text-xs font-semibold ${r.status === 'Posted' ? 'bg-emerald-100 text-emerald-700' : 'bg-red-100 text-red-700'}`}>{r.status}</span>
              </td>
              <td className={`${td} text-right`}>{money(r.grandTotal)}</td>
              <td className={`${td} text-right text-emerald-700 font-semibold`}>{money(r.grossProfit)}</td>
              <td className={td}>{new Date(r.postedAt).toLocaleString()}</td>
              <td className={`${td} text-right`}>
                {isManager && r.status === 'Posted' &&
                  <button onClick={() => reverse(r.id, r.number)} className="bg-red-600 text-white px-3 py-1 rounded-md text-xs">Reverse</button>}
              </td>
            </tr>
          ))}
          {rows.length === 0 && <tr><td colSpan={7} className={`${td} text-gray-500`}>No sales yet — post one from POS.</td></tr>}
        </tbody>
      </table>
    </div>
  )
}
