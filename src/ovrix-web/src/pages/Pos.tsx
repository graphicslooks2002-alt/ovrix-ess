import { useEffect, useMemo, useState } from 'react'
import { api } from '../api'
import { useAuth } from '../auth'
import { money, type Branch, type Warehouse, type Item, type Shift } from '../types'

const CHANNELS = ['DineIn', 'Takeaway', 'Delivery', 'Online', 'Corporate']

interface CartLine { item: Item; qty: number }

export default function Pos() {
  const { session } = useAuth()
  const [branch, setBranch] = useState<Branch | null>(null)
  const [warehouse, setWarehouse] = useState<Warehouse | null>(null)
  const [items, setItems] = useState<Item[]>([])
  const [cart, setCart] = useState<CartLine[]>([])
  const [channel, setChannel] = useState(0)
  const [shift, setShift] = useState<Shift | null>(null)
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => { void boot() }, [])

  async function boot() {
    const branches = await api.get<Branch[]>('/api/org/branches')
    const b = branches.find(x => x.id === session?.branchId) ?? branches[0]
    setBranch(b)
    const whs = await api.get<Warehouse[]>(`/api/org/warehouses?branchId=${b.id}`)
    setWarehouse(whs[0])
    setItems(await api.get<Item[]>('/api/catalog/items?sellable=true'))
    setShift(await api.get<Shift | null>(`/api/sales/shifts/open?branchId=${b.id}`))
  }

  const totals = useMemo(() => {
    let sub = 0, tax = 0
    for (const l of cart) {
      const line = l.item.sellingPrice * l.qty
      sub += line
      tax += line * l.item.taxRatePct / 100
    }
    return { sub, tax, grand: sub + tax }
  }, [cart])

  function add(item: Item) {
    setCart(c => {
      const f = c.find(x => x.item.id === item.id)
      return f ? c.map(x => x.item.id === item.id ? { ...x, qty: x.qty + 1 } : x) : [...c, { item, qty: 1 }]
    })
  }
  const setQty = (id: string, qty: number) =>
    setCart(c => qty <= 0 ? c.filter(x => x.item.id !== id) : c.map(x => x.item.id === id ? { ...x, qty } : x))

  async function openShift() {
    if (!branch) return
    const s = await api.post<Shift>('/api/sales/shifts/open', { branchId: branch.id, openingFloat: 5000 })
    setShift(s); setMsg(`Shift opened (float ${money(s.openingFloat)})`)
  }

  async function post() {
    setErr(null); setMsg(null)
    if (!branch || !warehouse) return
    if (cart.length === 0) { setErr('Cart is empty.'); return }
    try {
      const body = {
        branchId: branch.id, warehouseId: warehouse.id, cashShiftId: shift?.id ?? null,
        channel, lines: cart.map(l => ({ itemId: l.item.id, qty: l.qty, unitPrice: null, lineDiscount: 0 })),
      }
      const r = await api.post<{ number: string; grandTotal: number; grossProfit: number }>('/api/sales', body)
      setMsg(`Sale ${r.number} posted · total ${money(r.grandTotal)} · profit ${money(r.grossProfit)}`)
      setCart([])
      setShift(await api.get<Shift | null>(`/api/sales/shifts/open?branchId=${branch.id}`))
    } catch (ex) { setErr((ex as Error).message) }
  }

  return (
    <div className="grid grid-cols-[1fr_360px] gap-5">
      <div>
        <div className="flex justify-between items-center">
          <h2 className="text-xl font-bold">POS · {branch?.name}</h2>
          {shift
            ? <span className="px-3 py-1 rounded-full text-xs font-semibold bg-emerald-100 text-emerald-700">Shift open</span>
            : <button onClick={openShift} className="px-3 py-1 rounded-full text-xs font-semibold bg-gold text-yellow-950">Open shift</button>}
        </div>
        <div className="grid gap-3 mt-4" style={{ gridTemplateColumns: 'repeat(auto-fill, minmax(150px, 1fr))' }}>
          {items.map(it => (
            <button key={it.id} onClick={() => add(it)}
              className="bg-white border border-gray-200 rounded-xl p-3.5 text-left shadow-sm hover:border-brand transition-colors">
              <div className="font-semibold text-[15px]">{it.nameEn}</div>
              <div className="text-[11px] text-gray-500 uppercase my-1">{it.type} · {it.sku}</div>
              <div className="text-brand font-bold">{money(it.sellingPrice)}</div>
            </button>
          ))}
        </div>
      </div>

      <div className="bg-white rounded-xl p-5 shadow-sm self-start sticky top-5">
        <h3 className="font-bold mb-3">Order</h3>
        <label className="flex flex-col gap-1 text-[13px] text-gray-500 mb-3">Channel
          <select value={channel} onChange={e => setChannel(Number(e.target.value))}
            className="px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white text-ink">
            {CHANNELS.map((c, i) => <option key={c} value={i}>{c}</option>)}
          </select>
        </label>
        <div className="min-h-[120px] flex flex-col gap-2">
          {cart.length === 0 && <div className="text-gray-500 text-sm">Tap items to add.</div>}
          {cart.map(l => (
            <div key={l.item.id} className="grid grid-cols-[1fr_60px_80px] gap-2 items-center">
              <div className="text-sm">{l.item.nameEn}</div>
              <input type="number" min={0} value={l.qty}
                onChange={e => setQty(l.item.id, Number(e.target.value))}
                className="w-full text-center px-2 py-1.5 border border-gray-200 rounded-md text-sm" />
              <div className="text-right font-semibold">{money(l.item.sellingPrice * l.qty)}</div>
            </div>
          ))}
        </div>
        <div className="border-t border-gray-200 mt-3 pt-3 text-sm">
          <div className="flex justify-between py-1"><span>Subtotal</span><b>{money(totals.sub)}</b></div>
          <div className="flex justify-between py-1"><span>Tax</span><b>{money(totals.tax)}</b></div>
          <div className="flex justify-between border-t border-gray-200 mt-1.5 pt-2 text-lg font-bold text-brand">
            <span>Total</span><b>{money(totals.grand)}</b>
          </div>
        </div>
        {msg && <div className="bg-emerald-50 text-emerald-700 px-2.5 py-2 rounded-md text-sm mt-2">{msg}</div>}
        {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm mt-2">{err}</div>}
        <button onClick={post} disabled={cart.length === 0}
          className="w-full mt-3.5 bg-gold text-yellow-950 py-3 rounded-lg font-bold text-[15px] disabled:opacity-50">
          Post sale
        </button>
      </div>
    </div>
  )
}
