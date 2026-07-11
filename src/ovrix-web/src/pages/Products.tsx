import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type Item, type Costing } from '../types'

const th = 'bg-[#eef2f1] text-left px-3 py-2.5 text-xs uppercase text-gray-500'
const td = 'px-3 py-2.5 border-t border-gray-200 text-sm'

export default function Products() {
  const [items, setItems] = useState<Item[]>([])
  const [sel, setSel] = useState<Costing | null>(null)
  const [err, setErr] = useState<string | null>(null)

  useEffect(() => { void api.get<Item[]>('/api/catalog/items').then(setItems) }, [])

  async function inspect(id: string) {
    setErr(null); setSel(null)
    try { setSel(await api.get<Costing>(`/api/catalog/items/${id}/costing`)) }
    catch (ex) { setErr((ex as Error).message) }
  }

  const Row = ({ k, v }: { k: string; v: React.ReactNode }) => (
    <div className="flex justify-between py-2 border-b border-dashed border-gray-200 text-sm">
      <span className="text-gray-500">{k}</span><b>{v}</b>
    </div>
  )

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Products &amp; Costing</h2>
      <div className="grid grid-cols-[1fr_340px] gap-5 items-start">
        <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
          <thead><tr><th className={th}>SKU</th><th className={th}>Name</th><th className={th}>Type</th><th className={`${th} text-right`}>Price</th><th className={th}></th></tr></thead>
          <tbody>
            {items.map(i => (
              <tr key={i.id}>
                <td className={td}>{i.sku}</td><td className={td}>{i.nameEn}</td><td className={td}>{i.type}</td>
                <td className={`${td} text-right`}>{money(i.sellingPrice)}</td>
                <td className={`${td} text-right`}>
                  <button onClick={() => inspect(i.id)} className="bg-brand text-white px-3 py-1 rounded-md text-sm">Cost</button>
                </td>
              </tr>
            ))}
          </tbody>
        </table>

        <div className="bg-white p-5 rounded-xl shadow-sm">
          <h3 className="font-bold mb-3">Cost &amp; Profit</h3>
          {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm">{err}</div>}
          {!sel && !err && <div className="text-gray-500 text-sm">Select a product to compute its true cost from the locked recipe.</div>}
          {sel && (
            <div>
              <Row k="Product" v={sel.nameEn} />
              <Row k="Recipe version" v={sel.recipeVersion ?? '— (no recipe)'} />
              <Row k="Selling price" v={money(sel.sellingPrice)} />
              <Row k="Unit cost" v={money(sel.unitCost)} />
              <Row k="Gross profit" v={<span className="text-emerald-700">{money(sel.grossProfit)}</span>} />
              <Row k="Margin" v={`${sel.marginPct}%`} />
              <Row k="Break-even price" v={money(sel.breakEvenPrice)} />
              <Row k="Tax rate" v={`${sel.taxRatePct}%`} />
            </div>
          )}
        </div>
      </div>
    </div>
  )
}
