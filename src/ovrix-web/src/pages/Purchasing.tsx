import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type Supplier, type Item, type Warehouse, type Branch, type PoSummary, type PoDetail, type Receipt, type SupplierLedger } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2 text-xs uppercase text-gray-500'
const td = 'px-3 py-2 border-t border-gray-200 text-sm'
const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white w-full'

interface NewLine { itemId: string; qty: number; unitCost: number; taxRatePct: number }

export default function Purchasing() {
  const [suppliers, setSuppliers] = useState<Supplier[]>([])
  const [warehouse, setWarehouse] = useState<Warehouse | null>(null)
  const [branch, setBranch] = useState<Branch | null>(null)
  const [items, setItems] = useState<Item[]>([])
  const [pos, setPos] = useState<PoSummary[]>([])
  const [sel, setSel] = useState<PoDetail | null>(null)
  const [ledger, setLedger] = useState<SupplierLedger | null>(null)
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const [supplierId, setSupplierId] = useState('')
  const [lines, setLines] = useState<NewLine[]>([])
  const [approveException, setApproveException] = useState(false)

  useEffect(() => { void boot() }, [])

  async function boot() {
    const b = (await api.get<Branch[]>('/api/org/branches'))[0]; setBranch(b)
    setWarehouse((await api.get<Warehouse[]>(`/api/org/warehouses?branchId=${b.id}`))[0])
    const sup = await api.get<Supplier[]>('/api/purchasing/suppliers'); setSuppliers(sup); setSupplierId(sup[0]?.id ?? '')
    setItems((await api.get<Item[]>('/api/catalog/items')).filter(i => i.type !== 'Finished' && i.type !== 'Service'))
    await loadPos()
  }
  const loadPos = async () => setPos(await api.get<PoSummary[]>('/api/purchasing/orders'))

  async function openPo(id: string) {
    setErr(null); setMsg(null)
    const d = await api.get<PoDetail>(`/api/purchasing/orders/${id}`)
    setSel(d)
    setLedger(await api.get<SupplierLedger>(`/api/purchasing/suppliers/${d.supplierId}/ledger`))
  }

  const addLine = () => setLines(l => [...l, { itemId: items[0]?.id ?? '', qty: 1, unitCost: 0, taxRatePct: 16 }])
  const setLine = (i: number, patch: Partial<NewLine>) => setLines(l => l.map((x, j) => j === i ? { ...x, ...patch } : x))

  async function createPo() {
    setErr(null); setMsg(null)
    if (!branch || !warehouse || lines.length === 0) { setErr('Pick supplier and add at least one line.'); return }
    try {
      const r = await api.post<{ number: string }>('/api/purchasing/orders', {
        supplierId, branchId: branch.id, warehouseId: warehouse.id, requisitionId: null,
        expectedDate: null, notes: '', lines,
      })
      setMsg(`PO ${r.number} created (Draft).`); setLines([]); await loadPos()
    } catch (e) { setErr((e as Error).message) }
  }

  async function act(fn: () => Promise<void>) {
    setErr(null); setMsg(null)
    try { await fn(); if (sel) await openPo(sel.id); await loadPos() }
    catch (e) { setErr((e as Error).message) }
  }

  const approve = () => act(async () => { await api.post(`/api/purchasing/orders/${sel!.id}/approve`); setMsg('PO approved.') })

  const receive = () => act(async () => {
    const grnLines = sel!.lines.filter(l => l.receivedQty < l.qty)
      .map(l => ({ purchaseOrderLineId: l.id, itemId: l.itemId, qty: l.qty - l.receivedQty, unitCost: l.unitCost, batchNo: null, expiryDate: null }))
    if (grnLines.length === 0) throw new Error('Nothing outstanding to receive.')
    const g = await api.post<{ number: string }>('/api/purchasing/grn', { purchaseOrderId: sel!.id, warehouseId: sel!.warehouseId, lines: grnLines })
    setMsg(`Goods received (${g.number}) — stock + GRNI posted.`)
  })

  const invoice = () => act(async () => {
    const receipts = await api.get<Receipt[]>(`/api/purchasing/orders/${sel!.id}/receipts`)
    const grn = receipts.filter(r => r.status === 'Posted').at(-1)
    if (!grn) throw new Error('Receive goods before invoicing.')
    const r = await api.post<{ number: string; matchException: boolean; matchNote: string }>('/api/purchasing/invoices',
      { purchaseOrderId: sel!.id, goodsReceiptId: grn.id, approveException, lines: null })
    setMsg(`Invoice ${r.number} posted${r.matchException ? ` (exception: ${r.matchNote})` : ' — three-way matched'}.`)
  })

  const pay = () => act(async () => {
    if (!ledger || ledger.outstanding <= 0) throw new Error('Nothing outstanding.')
    const p = await api.post<{ number: string }>('/api/purchasing/payments',
      { supplierId: sel!.supplierId, invoiceId: null, amount: ledger.outstanding, method: 1 })
    setMsg(`Payment ${p.number} posted (bank).`)
  })

  return (
    <div className="max-w-[1200px]">
      <h2 className="text-xl font-bold mb-4">Purchasing</h2>
      <div className="grid grid-cols-[1fr_420px] gap-5 items-start">
        {/* left: create PO + list */}
        <div className="flex flex-col gap-5">
          <div className="bg-white p-4 rounded-xl shadow-sm">
            <h3 className="font-bold mb-3">New Purchase Order</h3>
            <div className="flex gap-2 mb-3">
              <select className={field} value={supplierId} onChange={e => setSupplierId(e.target.value)}>
                {suppliers.map(s => <option key={s.id} value={s.id}>{s.code} · {s.name}</option>)}
              </select>
              <button onClick={addLine} className="bg-brand-dark text-white px-3 rounded-md text-sm whitespace-nowrap">+ Line</button>
            </div>
            {lines.map((l, i) => (
              <div key={i} className="grid grid-cols-[1fr_70px_90px_70px_30px] gap-2 mb-2 items-center">
                <select className={field} value={l.itemId} onChange={e => setLine(i, { itemId: e.target.value })}>
                  {items.map(it => <option key={it.id} value={it.id}>{it.sku} · {it.nameEn}</option>)}
                </select>
                <input className={field} type="number" title="qty" value={l.qty} onChange={e => setLine(i, { qty: +e.target.value })} />
                <input className={field} type="number" title="unit cost" value={l.unitCost} onChange={e => setLine(i, { unitCost: +e.target.value })} />
                <input className={field} type="number" title="tax %" value={l.taxRatePct} onChange={e => setLine(i, { taxRatePct: +e.target.value })} />
                <button onClick={() => setLines(ls => ls.filter((_, j) => j !== i))} className="text-red-600">✕</button>
              </div>
            ))}
            {lines.length === 0 && <div className="text-gray-500 text-sm mb-2">Add lines (item · qty · unit cost · tax%).</div>}
            <button onClick={createPo} className="bg-brand text-white px-4 py-2 rounded-lg text-sm font-semibold">Create PO</button>
          </div>

          <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
            <thead><tr><th className={th}>Number</th><th className={th}>Supplier</th><th className={th}>Status</th><th className={`${th} text-right`}>Total</th><th className={th}></th></tr></thead>
            <tbody>
              {pos.map(p => (
                <tr key={p.id} className={sel?.id === p.id ? 'bg-emerald-50' : ''}>
                  <td className={td}>{p.number}</td><td className={td}>{p.supplier}</td>
                  <td className={td}><Status s={p.status} /></td>
                  <td className={`${td} text-right`}>{money(p.grandTotal)}</td>
                  <td className={`${td} text-right`}><button onClick={() => openPo(p.id)} className="bg-brand text-white px-3 py-1 rounded-md">Open</button></td>
                </tr>
              ))}
              {pos.length === 0 && <tr><td colSpan={5} className={`${td} text-gray-500`}>No purchase orders yet.</td></tr>}
            </tbody>
          </table>
        </div>

        {/* right: PO detail + actions */}
        <div className="bg-white p-4 rounded-xl shadow-sm sticky top-5">
          <h3 className="font-bold mb-1">Purchase Order</h3>
          {msg && <div className="bg-emerald-50 text-emerald-700 px-2.5 py-2 rounded-md text-sm mb-2">{msg}</div>}
          {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm mb-2">{err}</div>}
          {!sel && <div className="text-gray-500 text-sm">Select a PO to receive, invoice and pay.</div>}
          {sel && (
            <div>
              <div className="flex justify-between text-sm mb-2">
                <b>{sel.number}</b><Status s={sel.status} />
              </div>
              <div className="text-sm text-gray-500 mb-2">{sel.supplier}</div>
              <table className="w-full text-sm mb-3">
                <thead><tr><th className="text-left text-xs text-gray-500">Item</th><th className="text-right text-xs text-gray-500">Ord</th><th className="text-right text-xs text-gray-500">Recv</th><th className="text-right text-xs text-gray-500">Cost</th></tr></thead>
                <tbody>
                  {sel.lines.map(l => (
                    <tr key={l.id}><td className="py-1">{l.item}</td><td className="py-1 text-right">{l.qty}</td>
                      <td className="py-1 text-right">{l.receivedQty}</td><td className="py-1 text-right">{money(l.unitCost)}</td></tr>
                  ))}
                </tbody>
              </table>
              <div className="flex justify-between text-sm border-t border-gray-200 pt-2 mb-3">
                <span>Sub {money(sel.subTotal)} · Tax {money(sel.taxTotal)}</span><b>Total {money(sel.grandTotal)}</b>
              </div>

              <div className="flex flex-wrap gap-2 mb-3">
                {sel.status === 'Draft' && <Btn onClick={approve}>Approve</Btn>}
                {(sel.status === 'Approved' || sel.status === 'PartiallyReceived') && <Btn onClick={receive}>Receive goods</Btn>}
                {(sel.status === 'PartiallyReceived' || sel.status === 'Received') && <Btn onClick={invoice}>Post invoice</Btn>}
              </div>
              <label className="flex items-center gap-2 text-xs text-gray-600 mb-3">
                <input type="checkbox" checked={approveException} onChange={e => setApproveException(e.target.checked)} />
                Authorise three-way-match exception (rate/qty out of tolerance)
              </label>

              {ledger && (
                <div className="border-t border-gray-200 pt-3">
                  <div className="flex justify-between text-sm"><span className="text-gray-500">Supplier outstanding (AP)</span><b>{money(ledger.outstanding)}</b></div>
                  <button onClick={pay} disabled={ledger.outstanding <= 0}
                    className="w-full mt-2 bg-gold text-yellow-950 py-2 rounded-lg text-sm font-semibold disabled:opacity-40">Pay outstanding (bank)</button>
                </div>
              )}
            </div>
          )}
        </div>
      </div>
    </div>
  )
}

function Status({ s }: { s: string }) {
  const map: Record<string, string> = {
    Draft: 'bg-gray-200 text-gray-700', Approved: 'bg-blue-100 text-blue-700',
    PartiallyReceived: 'bg-amber-100 text-amber-700', Received: 'bg-emerald-100 text-emerald-700',
    Cancelled: 'bg-red-100 text-red-700',
  }
  return <span className={`px-2 py-0.5 rounded-full text-xs font-semibold ${map[s] ?? 'bg-gray-200'}`}>{s}</span>
}
function Btn({ onClick, children }: { onClick: () => void; children: React.ReactNode }) {
  return <button onClick={onClick} className="bg-brand text-white px-3 py-1.5 rounded-md text-sm">{children}</button>
}
