import { useEffect, useState } from 'react'
import { api } from '../api'
import { money, type AccountRow, type VoucherRow } from '../types'

const TYPES = ['CashReceipt', 'CashPayment', 'BankReceipt', 'BankPayment', 'Journal']
const th = 'bg-[#eef2f1] text-left px-3 py-2 text-xs uppercase text-gray-500'
const td = 'px-3 py-2 border-t border-gray-200 text-sm'
const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white w-full'
const lbl = 'flex flex-col gap-1 text-[13px] text-gray-500'

export default function Vouchers() {
  const [accounts, setAccounts] = useState<AccountRow[]>([])
  const [rows, setRows] = useState<VoucherRow[]>([])
  const [msg, setMsg] = useState<string | null>(null)
  const [err, setErr] = useState<string | null>(null)

  const [type, setType] = useState(1)           // CashPayment
  const [amount, setAmount] = useState(0)
  const [counter, setCounter] = useState('')
  const [other, setOther] = useState('')
  const [memo, setMemo] = useState('')

  useEffect(() => { void boot() }, [])
  async function boot() {
    const a = await api.get<AccountRow[]>('/api/accounting/accounts')
    setAccounts(a); setCounter(a[0]?.code ?? ''); setOther(a[0]?.code ?? '')
    await load()
  }
  const load = () => api.get<VoucherRow[]>('/api/vouchers').then(setRows)

  const counterLabel = type === 4 ? 'Debit account' : (type === 0 || type === 2) ? 'Received into (credit account)' : 'Paid for (debit account)'

  async function submit(e: React.FormEvent) {
    e.preventDefault(); setMsg(null); setErr(null)
    try {
      const v = await api.post<{ number: string }>('/api/vouchers', {
        type, amount, counterAccountCode: counter, otherAccountCode: type === 4 ? other : null, memo, branchId: null,
      })
      setMsg(`Voucher ${v.number} posted.`); setAmount(0); setMemo(''); await load()
    } catch (ex) { setErr((ex as Error).message) }
  }

  return (
    <div className="max-w-[1100px]">
      <h2 className="text-xl font-bold mb-4">Vouchers</h2>
      <div className="grid grid-cols-[360px_1fr] gap-5 items-start">
        <form onSubmit={submit} className="bg-white p-4 rounded-xl shadow-sm flex flex-col gap-3">
          <h3 className="font-bold">New voucher</h3>
          <label className={lbl}>Type
            <select className={field} value={type} onChange={e => setType(+e.target.value)}>
              {TYPES.map((t, i) => <option key={t} value={i}>{t}</option>)}
            </select>
          </label>
          <label className={lbl}>Amount
            <input className={field} type="number" value={amount} onChange={e => setAmount(+e.target.value)} />
          </label>
          <label className={lbl}>{counterLabel}
            <select className={field} value={counter} onChange={e => setCounter(e.target.value)}>
              {accounts.map(a => <option key={a.id} value={a.code}>{a.code} · {a.name}</option>)}
            </select>
          </label>
          {type === 4 && (
            <label className={lbl}>Credit account
              <select className={field} value={other} onChange={e => setOther(e.target.value)}>
                {accounts.map(a => <option key={a.id} value={a.code}>{a.code} · {a.name}</option>)}
              </select>
            </label>
          )}
          <label className={lbl}>Memo
            <input className={field} value={memo} onChange={e => setMemo(e.target.value)} />
          </label>
          {msg && <div className="bg-emerald-50 text-emerald-700 px-2.5 py-2 rounded-md text-sm">{msg}</div>}
          {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm">{err}</div>}
          <button className="bg-brand text-white py-2.5 rounded-lg font-semibold">Post voucher</button>
        </form>

        <table className="w-full border-collapse bg-white rounded-xl overflow-hidden shadow-sm">
          <thead><tr><th className={th}>Number</th><th className={th}>Type</th><th className={`${th} text-right`}>Amount</th><th className={th}>Dr / Cr</th><th className={th}>Memo</th></tr></thead>
          <tbody>
            {rows.map(v => (
              <tr key={v.id}>
                <td className={td}>{v.number}</td><td className={td}>{v.type}</td>
                <td className={`${td} text-right`}>{money(v.amount)}</td>
                <td className={td}>{v.debitAccountCode} / {v.creditAccountCode}</td>
                <td className={`${td} text-gray-600`}>{v.memo}</td>
              </tr>
            ))}
            {rows.length === 0 && <tr><td colSpan={5} className={`${td} text-gray-500`}>No vouchers yet.</td></tr>}
          </tbody>
        </table>
      </div>
    </div>
  )
}
