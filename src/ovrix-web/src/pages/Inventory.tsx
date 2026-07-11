import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type Branch, type Warehouse, type Item, type Balance } from '../types'

const TYPES = ['GrnReceipt', 'OpeningStock', 'Wastage', 'Adjustment']
const th = 'bg-[#eef2f1] text-left px-3 py-2.5 text-xs uppercase text-gray-500'
const td = 'px-3 py-2.5 border-t border-gray-200 text-sm'
const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white'
const lbl = 'flex flex-col gap-1 text-[13px] text-gray-500'

export default function Inventory() {
  const [warehouse, setWarehouse] = useState<Warehouse | null>(null)
  const [items, setItems] = useState<Item[]>([])
  const [rows, setRows] = useState<Balance[]>([])
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const [itemId, setItemId] = useState('')
  const [qty, setQty] = useState(10)
  const [type, setType] = useState('GrnReceipt')
  const [unitCost, setUnitCost] = useState(0)

  useEffect(() => { void boot() }, [])

  async function boot() {
    const branches = await api.get<Branch[]>('/api/org/branches')
    const whs = await api.get<Warehouse[]>(`/api/org/warehouses?branchId=${branches[0].id}`)
    setWarehouse(whs[0])
    const its = await api.get<Item[]>('/api/catalog/items')
    setItems(its); setItemId(its[0]?.id ?? '')
    await load(whs[0].id)
  }

  async function load(whId: string) {
    setRows(await api.get<Balance[]>(`/api/inventory/balances?warehouseId=${whId}`))
  }

  async function submit(e: React.FormEvent) {
    e.preventDefault(); setMsg(null); setErr(null)
    if (!warehouse) return
    try {
      await api.post('/api/inventory/adjust', { itemId, warehouseId: warehouse.id, qty, type, unitCost })
      setMsg('Stock movement recorded.')
      await load(warehouse.id)
    } catch (ex) { setErr((ex as Error).message) }
  }

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Inventory · {warehouse?.name}</h2>
      <div className="grid grid-cols-[1fr_340px] gap-5 items-start">
        <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
          <thead><tr><th className={th}>SKU</th><th className={th}>Item</th><th className={`${th} text-right`}>Balance</th><th className={th}>UOM</th></tr></thead>
          <tbody>
            {rows.map(r => (
              <tr key={r.itemId}>
                <td className={td}>{r.sku}</td><td className={td}>{r.nameEn}</td>
                <td className={`${td} text-right ${r.balance <= 0 ? 'text-red-700 font-bold' : ''}`}>{money(r.balance)}</td>
                <td className={td}>{r.uom}</td>
              </tr>
            ))}
          </tbody>
        </table>

        <form onSubmit={submit} className="bg-white p-5 rounded-xl shadow-sm flex flex-col gap-3">
          <h3 className="font-bold">Receive / Adjust stock</h3>
          <label className={lbl}>Item
            <select value={itemId} onChange={e => setItemId(e.target.value)} className={field}>
              {items.map(i => <option key={i.id} value={i.id}>{i.sku} · {i.nameEn}</option>)}
            </select>
          </label>
          <label className={lbl}>Movement type
            <select value={type} onChange={e => setType(e.target.value)} className={field}>
              {TYPES.map(t => <option key={t} value={t}>{t}</option>)}
            </select>
          </label>
          <label className={lbl}>Quantity (negative to reduce)
            <input type="number" value={qty} onChange={e => setQty(Number(e.target.value))} className={field} />
          </label>
          <label className={lbl}>Unit cost (GRN updates item latest cost)
            <input type="number" value={unitCost} onChange={e => setUnitCost(Number(e.target.value))} className={field} />
          </label>
          {msg && <div className="bg-emerald-50 text-emerald-700 px-2.5 py-2 rounded-md text-sm">{msg}</div>}
          {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm">{err}</div>}
          <button className="bg-brand text-white py-2.5 rounded-lg font-semibold">Record movement</button>
        </form>
      </div>
    </div>
  )
}
