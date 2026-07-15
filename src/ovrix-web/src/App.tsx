import { NavLink, Outlet, useNavigate } from 'react-router-dom'
import { useAuth } from './auth'

const linkBase = 'px-3 py-2.5 rounded-lg text-sm no-underline transition-colors'
const linkCls = ({ isActive }: { isActive: boolean }) =>
  isActive
    ? `${linkBase} bg-white text-brand font-semibold`
    : `${linkBase} text-brand-light hover:bg-brand-dark`

export default function App() {
  const { session, logout } = useAuth()
  const nav = useNavigate()

  return (
    <div className="grid grid-cols-[230px_1fr] min-h-screen bg-[#f4f6f5]">
      <aside className="bg-brand text-brand-light flex flex-col p-4">
        <div className="px-2 pb-5 text-[22px] font-extrabold text-white tracking-wide">
          Ovrix <span className="text-gold">ESS</span>
        </div>
        <nav className="flex flex-col gap-1 flex-1">
          <NavLink to="/" end className={linkCls}>POS</NavLink>
          <NavLink to="/products" className={linkCls}>Products &amp; Costing</NavLink>
          <NavLink to="/inventory" className={linkCls}>Inventory</NavLink>
          <NavLink to="/purchasing" className={linkCls}>Purchasing</NavLink>
          <NavLink to="/production" className={linkCls}>Production</NavLink>
          <NavLink to="/sales" className={linkCls}>Sales</NavLink>
          <NavLink to="/accounting" className={linkCls}>Accounting</NavLink>
          <NavLink to="/vouchers" className={linkCls}>Vouchers</NavLink>
          <NavLink to="/tax" className={linkCls}>Tax</NavLink>
          <NavLink to="/audit" className={linkCls}>Audit</NavLink>
        </nav>
        <div className="border-t border-white/15 pt-3.5 text-[13px]">
          <div className="text-white font-semibold">{session?.fullName}</div>
          <div className="text-gold mb-2">{session?.role}</div>
          <button
            onClick={() => { logout(); nav('/login') }}
            className="w-full border border-white/30 text-white py-1.5 rounded-lg hover:bg-brand-dark">
            Log out
          </button>
        </div>
      </aside>
      <main className="p-7 overflow-auto"><Outlet /></main>
    </div>
  )
}
