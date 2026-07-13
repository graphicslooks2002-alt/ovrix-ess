import { useEffect, useState } from 'react'
import { api } from '../api'
import type { AuditRow } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2 text-xs uppercase text-gray-500'
const td = 'px-3 py-2 border-t border-gray-200 text-sm'

export default function Audit() {
  const [rows, setRows] = useState<AuditRow[]>([])
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => {
    api.get<AuditRow[]>('/api/audit?take=300').then(setRows).catch(e => setErr((e as Error).message))
  }, [])

  const tone = (a: string) =>
    a.includes('Reverse') || a.includes('Failed') || a.includes('Exception') || a.includes('Override')
      ? 'text-red-700' : a.startsWith('Auth') ? 'text-gray-500' : 'text-brand'

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Audit Trail</h2>
      <p className="text-gray-500 text-sm mb-3">Immutable, append-only record of sensitive actions (blueprint §17.3).</p>
      {err && <div className="bg-red-50 text-red-700 px-3 py-2 rounded-md text-sm mb-3">{err}</div>}
      <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
        <thead><tr><th className={th}>When</th><th className={th}>User</th><th className={th}>Action</th><th className={th}>Detail</th></tr></thead>
        <tbody>
          {rows.map(r => (
            <tr key={r.id}>
              <td className={`${td} whitespace-nowrap`}>{new Date(r.at).toLocaleString()}</td>
              <td className={td}>{r.user}</td>
              <td className={`${td} font-semibold ${tone(r.action)}`}>{r.action}</td>
              <td className={`${td} text-gray-600`}>{r.summary}</td>
            </tr>
          ))}
          {rows.length === 0 && !err && <tr><td colSpan={4} className={`${td} text-gray-500`}>No audit entries.</td></tr>}
        </tbody>
      </table>
    </div>
  )
}
