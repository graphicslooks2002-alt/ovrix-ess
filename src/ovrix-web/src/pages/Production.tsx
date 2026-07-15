import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type Branch, type Warehouse, type Item, type ProductionRow } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2 text-xs uppercase text-gray-500'
const td = 'px-3 py-2 border-t border-gray-200 text-sm'
const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white w-full'
const lbl = 'flex flex-col gap-1 text-[13px] text-gray-500'

const STATUS: Record<string, string> = {
  Planned: 'bg-gray-200 text-gray-700', Released: 'bg-blue-100 text-blue-700',
  Completed: 'bg-emerald-100 text-emerald-700', Cancelled: 'bg-red-100 text-red-700',
}

export default function Production() {
  const [branch, setBranch] = useState<Branch | null>(null)
  const [warehouse, setWarehouse] = useState<Warehouse | null>(null)
  const [items, setItems] = useState<Item[]>([])
  const [rows, setRows] = useState<ProductionRow[]>([])
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const [itemId, setItemId] = useState('')
  const [plannedQty, setPlannedQty] = useState(10)

  // completion form
  const [openId, setOpenId] = useState<string | null>(null)
  const [output, setOutput] = useState(0)
  const [wastage, setWastage] = useState(0)
  const [labour, setLabour] = useState(60)
  const [batchNo, setBatchNo] = useState('')
  const [expiry, setExpiry] = useState('')
  const [reason, setReason] = useState('')

  useEffect(() => { void boot() }, [])
  async function boot() {
    const b = (await api.get<Branch[]>('/api/org/branches'))[0]; setBranch(b)
    setWarehouse((await api.get<Warehouse[]>(`/api/org/warehouses?branchId=${b.id}`))[0])
    const its = (await api.get<Item[]>('/api/catalog/items')).filter(i => i.type === 'Finished' || i.type === 'SemiFinished')
    setItems(its); setItemId(its[0]?.id ?? '')
    await load()
  }
  const load = () => api.get<ProductionRow[]>('/api/production/orders').then(setRows)

  async function act(fn: () => Promise<void>) {
    setMsg(null); setErr(null)
    try { await fn(); await load() } catch (e) { setErr((e as Error).message) }
  }

  const create = () => act(async () => {
    const r = await api.post<{ number: string; standardUnitCost: number; recipeVersion: number }>(
      '/api/production/orders', { itemId, warehouseId: warehouse!.id, branchId: branch!.id, plannedQty, plannedDate: null })
    setMsg(`${r.number} planned · standard cost ${money(r.standardUnitCost)} (recipe v${r.recipeVersion})`)
  })

  const release = (id: string) => act(async () => {
    const r = await api.post<{ number: string; wipCost: number }>(`/api/production/orders/${id}/release`, {})
    setMsg(`${r.number} released — materials issued FEFO into WIP (${money(r.wipCost)})`)
  })

  const complete = (id: string) => act(async () => {
    const r = await api.post<{ number: string; yieldPct: number; actualUnitCost: number; costVariance: number }>(
      `/api/production/orders/${id}/complete`, {
        actualOutputQty: output, actualWastageQty: wastage, labourMinutes: labour,
        line: null, shift: null, quality: 'Released', varianceReason: reason || null,
        batchNo: batchNo || null, expiryDate: expiry ? new Date(expiry).toISOString() : null,
      })
    setMsg(`${r.number} completed · yield ${r.yieldPct}% · actual cost ${money(r.actualUnitCost)} · variance ${money(r.costVariance)}`)
    setOpenId(null); setBatchNo(''); setExpiry(''); setReason('')
  })

  return (
    <div className="max-w-[1200px]">
      <h2 className="text-xl font-bold mb-1">Production · Central Kitchen</h2>
      <p className="text-gray-500 text-sm mb-4">
        Plan a batch, issue the recipe's materials into WIP (FEFO), then record actual output and wastage.
        Output is received at actual batch cost, so a low yield raises unit cost and shows as variance.
      </p>
      {msg && <div className="bg-emerald-50 text-emerald-700 px-3 py-2 rounded-md text-sm mb-3">{msg}</div>}
      {err && <div className="bg-red-50 text-red-700 px-3 py-2 rounded-md text-sm mb-3">{err}</div>}

      <div className="bg-white p-4 rounded-xl shadow-sm mb-5 flex items-end gap-3">
        <label className={`${lbl} flex-1`}>Produce
          <select className={field} value={itemId} onChange={e => setItemId(e.target.value)}>
            {items.map(i => <option key={i.id} value={i.id}>{i.sku} · {i.nameEn}</option>)}
          </select>
        </label>
        <label className={lbl}>Planned qty
          <input className={field} type="number" value={plannedQty} onChange={e => setPlannedQty(+e.target.value)} />
        </label>
        <button onClick={create} className="bg-brand text-white px-4 py-2 rounded-lg text-sm font-semibold">Plan batch</button>
      </div>

      <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
        <thead><tr>
          <th className={th}>Number</th><th className={th}>Item</th><th className={th}>Status</th>
          <th className={`${th} text-right`}>Plan</th><th className={`${th} text-right`}>Actual</th>
          <th className={`${th} text-right`}>Yield</th><th className={`${th} text-right`}>Std cost</th>
          <th className={`${th} text-right`}>Actual cost</th><th className={`${th} text-right`}>Variance</th>
          <th className={th}>Batch</th><th className={th}></th>
        </tr></thead>
        <tbody>
          {rows.map(r => (
            <tr key={r.id}>
              <td className={td}>{r.number}</td>
              <td className={td}>{r.item}</td>
              <td className={td}><span className={`px-2 py-0.5 rounded-full text-xs font-semibold ${STATUS[r.status] ?? ''}`}>{r.status}</span></td>
              <td className={`${td} text-right`}>{r.plannedQty}</td>
              <td className={`${td} text-right`}>{r.actualOutputQty || '—'}</td>
              <td className={`${td} text-right`}>{r.yieldPct ? `${r.yieldPct}%` : '—'}</td>
              <td className={`${td} text-right`}>{money(r.standardUnitCost)}</td>
              <td className={`${td} text-right`}>{r.actualUnitCost ? money(r.actualUnitCost) : '—'}</td>
              <td className={`${td} text-right ${r.costVariance > 0 ? 'text-red-700 font-semibold' : r.costVariance < 0 ? 'text-emerald-700' : ''}`}>
                {r.status === 'Completed' ? money(r.costVariance) : '—'}
              </td>
              <td className={td}>{r.batchNo ?? '—'}</td>
              <td className={`${td} text-right`}>
                {r.status === 'Planned' &&
                  <button onClick={() => release(r.id)} className="bg-brand text-white px-3 py-1 rounded-md text-xs">Release</button>}
                {r.status === 'Released' &&
                  <button onClick={() => { setOpenId(r.id); setOutput(r.plannedQty) }} className="bg-gold text-yellow-950 px-3 py-1 rounded-md text-xs font-semibold">Complete</button>}
              </td>
            </tr>
          ))}
          {rows.length === 0 && <tr><td colSpan={11} className={`${td} text-gray-500`}>No production orders yet.</td></tr>}
        </tbody>
      </table>

      {openId && (
        <div className="bg-white p-4 rounded-xl shadow-sm mt-5 max-w-[720px]">
          <h3 className="font-bold mb-3">Record actual output</h3>
          <div className="grid grid-cols-3 gap-3">
            <label className={lbl}>Good output<input className={field} type="number" value={output} onChange={e => setOutput(+e.target.value)} /></label>
            <label className={lbl}>Wastage<input className={field} type="number" value={wastage} onChange={e => setWastage(+e.target.value)} /></label>
            <label className={lbl}>Labour (min)<input className={field} type="number" value={labour} onChange={e => setLabour(+e.target.value)} /></label>
            <label className={lbl}>Batch no<input className={field} value={batchNo} onChange={e => setBatchNo(e.target.value)} placeholder="auto = order no" /></label>
            <label className={lbl}>Expiry<input className={field} type="date" value={expiry} onChange={e => setExpiry(e.target.value)} /></label>
            <label className={lbl}>Variance reason<input className={field} value={reason} onChange={e => setReason(e.target.value)} /></label>
          </div>
          <div className="flex gap-2 mt-3">
            <button onClick={() => complete(openId)} className="bg-brand text-white px-4 py-2 rounded-lg text-sm font-semibold">Receive batch</button>
            <button onClick={() => setOpenId(null)} className="border border-gray-200 px-4 py-2 rounded-lg text-sm">Cancel</button>
          </div>
        </div>
      )}
    </div>
  )
}
