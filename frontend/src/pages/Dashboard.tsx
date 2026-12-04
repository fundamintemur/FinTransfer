import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { http, errorMessage, money, type Account } from '../api'
import { useAuth } from '../auth'
import { ErrorBox, Field, Loading } from '../components/ui'

export default function Dashboard() {
  const { session } = useAuth()
  const isAdmin = session?.role === 'Admin'
  const [accounts, setAccounts] = useState<Account[] | null>(null)
  const [error, setError] = useState<string | null>(null)
  const [currency, setCurrency] = useState('TRY')
  const [customerId, setCustomerId] = useState('')

  const load = useCallback(async () => {
    try { setAccounts((await http.get<Account[]>('/accounts')).data) } catch (err) { setError(errorMessage(err)) }
  }, [])
  useEffect(() => { void load() }, [load])

  async function create(event: FormEvent) {
    event.preventDefault(); setError(null)
    try {
      await http.post('/accounts', { currency, customerId: isAdmin ? customerId : undefined })
      await load()
    } catch (err) { setError(errorMessage(err)) }
  }

  return (
    <div className="space-y-6">
      <h1 className="text-xl font-semibold">Hesaplarım</h1>
      <ErrorBox message={error} />
      {accounts === null ? <Loading /> : accounts.length === 0 ? (
        <p className="text-sm text-slate-500">Henüz hesap yok. Aşağıdan yeni bir hesap açabilirsiniz.</p>
      ) : (
        <div className="grid gap-4 sm:grid-cols-2 lg:grid-cols-3">
          {accounts.map((account) => (
            <Link key={account.id} to={`/accounts/${account.id}`} className="card block transition hover:border-indigo-300">
              <div className="flex items-center justify-between text-xs text-slate-500">
                <span className="font-mono">{account.accountNumber}</span>
                <span className={account.isActive ? 'text-emerald-600' : 'text-red-600'}>{account.isActive ? 'Aktif' : 'Pasif'}</span>
              </div>
              <div className="mt-3 text-2xl font-semibold tabular-nums">{money(account.balance, account.currency)}</div>
              <div className="mt-1 text-xs text-slate-500">{account.customerName}</div>
            </Link>
          ))}
        </div>
      )}
      <form onSubmit={create} className="card flex flex-wrap items-end gap-3">
        {isAdmin && <div className="min-w-72 flex-1"><Field label="Müşteri ID"><input className="input" required value={customerId} onChange={(event) => setCustomerId(event.target.value)} /></Field></div>}
        <Field label="Para birimi">
          <select className="input" value={currency} onChange={(event) => setCurrency(event.target.value)}>
            <option>TRY</option><option>USD</option><option>EUR</option>
          </select>
        </Field>
        <button className="btn">Yeni hesap aç</button>
      </form>
    </div>
  )
}
