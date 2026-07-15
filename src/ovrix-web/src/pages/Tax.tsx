import { useEffect, useState } from 'react'
import { api } from '../api'
import type { TaxRuleRow } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2 text-xs uppercase text-gray-500'
const td = 'px-3 py-2 border-t border-gray-200 text-sm'
const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white w-full'
const lbl = 'flex flex-col gap-1 text-[13px] text-gray-500'
const GROUPS = ['STANDARD', 'ZERO', 'EXEMPT']

export default function Tax() {
  const [rules, setRules] = useState<TaxRuleRow[]>([])
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)
  const [preview, setPreview] = useState<string>('')

  const [name, setName] = useState('Sales tax standard')
  const [docType, setDocType] = useState('Sale')
  const [group, setGroup] = useState('STANDARD')
  const [rate, setRate] = useState(16)
  const [inclusive, setInclusive] = useState(false)
  const [recoverable, setRecoverable] = useState(true)
  const [from, setFrom] = useState(new Date().toISOString().slice(0, 10))

  useEffect(() => { void load() }, [])
  const load = () => api.get<TaxRuleRow[]>('/api/tax/rules').then(setRules)

  async function resolve() {
    setErr(null)
    try {
      const r = await api.get<{ matched: boolean; rate: number; ruleName: string; version: number }>(
        `/api/tax/resolve?taxGroup=${group}&docType=${docType}`)
      setPreview(r.matched ? `${r.rate}% — ${r.ruleName} (v${r.version})` : 'no rule matches — item fallback rate applies')
    } catch (e) { setErr((e as Error).message) }
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault(); setMsg(null); setErr(null)
    try {
      const r = await api.post<{ version: number }>('/api/tax/rules', {
        name, type: 'SalesTax', docType, itemTaxGroup: group, branchId: null, region: null, partyCategory: null,
        rate, isInclusive: inclusive, isRecoverable: recoverable,
        effectiveFrom: new Date(from).toISOString(), priority: 0,
      })
      setMsg(`Rule saved as v${r.version}. Any previous version was closed at this effective date — posted transactions keep their original rule.`)
      await load()
    } catch (ex) { setErr((ex as Error).message) }
  }

  return (
    <div className="max-w-[1150px]">
      <h2 className="text-xl font-bold mb-1">Tax Engine</h2>
      <p className="text-gray-500 text-sm mb-4">
        Configurable, effective-dated rules — rates are never hard-coded. Changing a rate creates a new
        version and closes the old one, so historical transactions keep the rule that applied then.
      </p>
      <div className="grid grid-cols-[1fr_340px] gap-5 items-start">
        <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
          <thead><tr>
            <th className={th}>Name</th><th className={th}>Doc</th><th className={th}>Group</th>
            <th className={`${th} text-right`}>Rate</th><th className={th}>Basis</th>
            <th className={th}>Effective</th><th className={th}>V</th>
          </tr></thead>
          <tbody>
            {rules.map(r => {
              const open = !r.effectiveTo
              return (
                <tr key={r.id} className={open ? '' : 'opacity-50'}>
                  <td className={td}>{r.name}</td>
                  <td className={td}>{r.docType}</td>
                  <td className={td}>{r.itemTaxGroup ?? 'any'}</td>
                  <td className={`${td} text-right font-semibold`}>{r.rate}%</td>
                  <td className={td}>{r.isInclusive ? 'inclusive' : 'exclusive'}{r.isRecoverable ? '' : ' · non-recov'}</td>
                  <td className={td}>
                    {new Date(r.effectiveFrom).toLocaleDateString()} → {r.effectiveTo ? new Date(r.effectiveTo).toLocaleDateString() : 'open'}
                  </td>
                  <td className={td}>{r.version}</td>
                </tr>
              )
            })}
            {rules.length === 0 && <tr><td colSpan={7} className={`${td} text-gray-500`}>No tax rules.</td></tr>}
          </tbody>
        </table>

        <form onSubmit={submit} className="bg-white p-4 rounded-xl shadow-sm flex flex-col gap-3">
          <h3 className="font-bold">New rule version</h3>
          <label className={lbl}>Name<input className={field} value={name} onChange={e => setName(e.target.value)} /></label>
          <div className="grid grid-cols-2 gap-2">
            <label className={lbl}>Document
              <select className={field} value={docType} onChange={e => setDocType(e.target.value)}>
                <option value="Sale">Sale</option><option value="Purchase">Purchase</option>
              </select>
            </label>
            <label className={lbl}>Tax group
              <select className={field} value={group} onChange={e => setGroup(e.target.value)}>
                {GROUPS.map(g => <option key={g} value={g}>{g}</option>)}
              </select>
            </label>
          </div>
          <div className="grid grid-cols-2 gap-2">
            <label className={lbl}>Rate %<input className={field} type="number" value={rate} onChange={e => setRate(+e.target.value)} /></label>
            <label className={lbl}>Effective from<input className={field} type="date" value={from} onChange={e => setFrom(e.target.value)} /></label>
          </div>
          <label className="flex items-center gap-2 text-[13px] text-gray-600">
            <input type="checkbox" checked={inclusive} onChange={e => setInclusive(e.target.checked)} /> Price includes tax
          </label>
          <label className="flex items-center gap-2 text-[13px] text-gray-600">
            <input type="checkbox" checked={recoverable} onChange={e => setRecoverable(e.target.checked)} /> Recoverable
          </label>
          {msg && <div className="bg-emerald-50 text-emerald-700 px-2.5 py-2 rounded-md text-sm">{msg}</div>}
          {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm">{err}</div>}
          <button className="bg-brand text-white py-2.5 rounded-lg font-semibold">Save rule version</button>
          <button type="button" onClick={resolve} className="border border-gray-200 py-2 rounded-lg text-sm">Preview what applies now</button>
          {preview && <div className="text-sm bg-gray-50 px-2.5 py-2 rounded-md">{preview}</div>}
        </form>
      </div>
    </div>
  )
}
