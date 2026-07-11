import { useState } from 'react'
import { useNavigate } from 'react-router-dom'
import { useAuth } from '../auth'

export default function Login() {
  const { login } = useAuth()
  const nav = useNavigate()
  const [username, setUsername] = useState('admin')
  const [password, setPassword] = useState('admin123')
  const [err, setErr] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(e: React.FormEvent) {
    e.preventDefault()
    setErr(null); setBusy(true)
    try { await login(username, password); nav('/') }
    catch (ex) { setErr((ex as Error).message) }
    finally { setBusy(false) }
  }

  const field = 'px-2.5 py-2 border border-gray-200 rounded-md text-sm bg-white'

  return (
    <div className="min-h-screen grid place-items-center bg-[#f4f6f5]">
      <form onSubmit={submit}
        className="bg-white p-8 rounded-2xl w-[340px] shadow-xl flex flex-col gap-3">
        <div className="text-3xl font-extrabold text-brand">Ovrix <span className="text-gold">ESS</span></div>
        <p className="text-gray-500 text-sm -mt-2">Food Industry ERP — POS &amp; Inventory</p>
        <label className="flex flex-col gap-1 text-[13px] text-gray-500">Username
          <input className={field} value={username} onChange={e => setUsername(e.target.value)} />
        </label>
        <label className="flex flex-col gap-1 text-[13px] text-gray-500">Password
          <input className={field} type="password" value={password} onChange={e => setPassword(e.target.value)} />
        </label>
        {err && <div className="bg-red-50 text-red-700 px-2.5 py-2 rounded-md text-sm">{err}</div>}
        <button disabled={busy}
          className="bg-brand text-white py-2.5 rounded-lg font-semibold disabled:opacity-60">
          {busy ? 'Signing in…' : 'Sign in'}
        </button>
        <div className="text-xs text-gray-500 text-center">
          Seed users: <b>admin</b>/admin123 · <b>cashier</b>/cashier123
        </div>
      </form>
    </div>
  )
}
