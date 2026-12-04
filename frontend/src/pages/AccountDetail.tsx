import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { useParams } from 'react-router-dom'
import { http, errorMessage, money, type Account, type Paged, type Transaction } from '../api'
import { useAuth } from '../auth'
import TransactionTable from '../components/TransactionTable'
import { ErrorBox, Field, Loading, SuccessBox } from '../components/ui'

type Mode = 'deposit' | 'withdraw' | 'transfer'
const modeTitles: Record<Mode, string> = { deposit: 'Para yatır', withdraw: 'Para çek', transfer: 'Transfer yap' }

export default function AccountDetail() {
  const { id } = useParams()
  const { session } = useAuth()
  const [account, setAccount] = useState<Account | null>(null)
  const [recentTransactions, setRecentTransactions] = useState<Transaction[]>([])
  const [error, setError] = useState<string | null>(null)
  const [successMessage, setSuccessMessage] = useState<string | null>(null)
  const [mode, setMode] = useState<Mode>('deposit')
  const [amount, setAmount] = useState('')
  const [destination, setDestination] = useState('')
  const [description, setDescription] = useState('')
  const [busy, setBusy] = useState(false)
  // Aynı form gönderimi tekrarlanırsa aynı anahtar gider; başarılı olunca yenilenir.
  const idempotencyKey = useRef(crypto.randomUUID())

  const load = useCallback(async () => {
    try {
      const [accountResponse, transactionsResponse] = await Promise.all([
        http.get<Account>(`/accounts/${id}`),
        http.get<Paged<Transaction>>('/transactions', { params: { accountId: id, pageSize: 10 } }),
      ])
      setAccount(accountResponse.data); setRecentTransactions(transactionsResponse.data.items)
    } catch (err) { setError(errorMessage(err)) }
  }, [id])
  useEffect(() => { void load() }, [load])

  // Aynı butona iki kez basılırsa çift işlem yazılmasın diye her istekle Idempotency-Key gider.
  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true); setError(null); setSuccessMessage(null)
    const body = mode === 'transfer'
      ? { sourceAccountId: id, destinationAccountNumber: destination, amount: Number(amount), description: description || null }
      : { accountId: id, amount: Number(amount), description: description || null }
    try {
      await http.post(`/transactions/${mode}`, body, { headers: { 'Idempotency-Key': idempotencyKey.current } })
      setSuccessMessage('İşlem tamamlandı.')
      setAmount(''); setDescription(''); setDestination('')
      idempotencyKey.current = crypto.randomUUID()
    } catch (err) {
      // Sunucu 422 ile "Failed" kaydı döndüyse işlem geçmişinde görünür; yeni deneme yeni anahtar ister.
      setError(errorMessage(err))
      if (typeof err === 'object' && err && 'response' in err && (err as { response?: { status?: number } }).response?.status === 422)
        idempotencyKey.current = crypto.randomUUID()
    } finally { setBusy(false); void load() }
  }

  async function toggleStatus() {
    if (!account) return
    try {
      await http.patch(`/accounts/${account.id}/status`, { isActive: !account.isActive })
      await load()
    } catch (err) { setError(errorMessage(err)) }
  }

  if (!account) return error ? <ErrorBox message={error} /> : <Loading />

  return (
    <div className="space-y-6">
      <div className="card flex flex-wrap items-center justify-between gap-4">
        <div>
          <div className="font-mono text-sm text-slate-500">{account.accountNumber} · {account.customerName}</div>
          <div className="mt-1 text-3xl font-semibold tabular-nums">{money(account.balance, account.currency)}</div>
        </div>
        <div className="flex items-center gap-3">
          <span className={`text-sm ${account.isActive ? 'text-emerald-600' : 'text-red-600'}`}>{account.isActive ? 'Aktif' : 'Pasif'}</span>
          {session?.role === 'Admin' && <button className="btn-secondary" onClick={toggleStatus}>{account.isActive ? 'Pasife al' : 'Aktifleştir'}</button>}
        </div>
      </div>

      <form onSubmit={submit} className="card space-y-4">
        <div className="flex gap-2">
          {(Object.keys(modeTitles) as Mode[]).map((option) => (
            <button type="button" key={option} onClick={() => { setMode(option); setError(null); setSuccessMessage(null) }}
              className={option === mode ? 'btn' : 'btn-secondary'}>{modeTitles[option]}</button>
          ))}
        </div>
        <ErrorBox message={error} /><SuccessBox message={successMessage} />
        <div className="grid gap-3 sm:grid-cols-3">
          {mode === 'transfer' && (
            <Field label="Alıcı hesap no (16 hane)">
              <input className="input font-mono" required pattern="\d{16}" maxLength={16} value={destination} onChange={(event) => setDestination(event.target.value)} />
            </Field>
          )}
          <Field label={`Tutar (${account.currency})`}>
            <input className="input" type="number" required min="0.01" step="0.01" value={amount} onChange={(event) => setAmount(event.target.value)} />
          </Field>
          <Field label="Açıklama (isteğe bağlı)">
            <input className="input" maxLength={250} value={description} onChange={(event) => setDescription(event.target.value)} />
          </Field>
        </div>
        <button className="btn" disabled={busy || !account.isActive}>{busy ? 'İşleniyor…' : modeTitles[mode]}</button>
      </form>

      <div className="card">
        <h2 className="mb-3 font-semibold">Son işlemler</h2>
        <TransactionTable items={recentTransactions} />
      </div>
    </div>
  )
}
