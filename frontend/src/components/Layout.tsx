import { NavLink, Outlet } from 'react-router-dom'
import { useAuth } from '../auth'

export default function Layout() {
  const { session, signOut } = useAuth()
  const navLinkClass = ({ isActive }: { isActive: boolean }) =>
    `rounded-lg px-3 py-1.5 text-sm ${isActive ? 'bg-indigo-50 font-medium text-indigo-700' : 'text-slate-600 hover:bg-slate-100'}`

  return (
    <div className="min-h-screen">
      <header className="border-b border-slate-200 bg-white">
        <div className="mx-auto flex max-w-6xl items-center gap-2 px-4 py-3">
          <span className="mr-4 font-semibold text-indigo-700">FinTransfer</span>
          <nav className="flex gap-1">
            <NavLink to="/" end className={navLinkClass}>Hesaplar</NavLink>
            <NavLink to="/transactions" className={navLinkClass}>İşlemler</NavLink>
            <NavLink to="/reports" className={navLinkClass}>Raporlar</NavLink>
            {session?.role === 'Admin' && <NavLink to="/customers" className={navLinkClass}>Müşteriler</NavLink>}
          </nav>
          <div className="ml-auto flex items-center gap-3 text-sm text-slate-600">
            <span>{session?.email} <span className="text-xs text-slate-400">({session?.role})</span></span>
            <button className="btn-secondary" onClick={signOut}>Çıkış</button>
          </div>
        </div>
      </header>
      <main className="mx-auto max-w-6xl px-4 py-6"><Outlet /></main>
    </div>
  )
}
