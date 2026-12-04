import { useCallback, useEffect, useRef, useState, type FormEvent } from 'react'
import { useParams } from 'react-router-dom'
import { http, errorMessage, money, type Account, type Paged, type Transaction } from '../api'
import { useAuth } from '../auth'
import TransactionTable from '../components/TransactionTable'
import { ErrorBox, Field, Loading, SuccessBox } from '../components/ui'

type Mode = 'deposit' | 'withdraw' | 'transfer'
const titles: Record<Mode, string> = { deposit: 'Para yatır', withdraw: 'Para çek', transfer: 'Transfer yap' }

export default function AccountDetail() {
  const { id } = useParams()
  const { session } = useAuth()
  const [account, setAccount] = useState<Account | null>(null)
  const [txs, setTxs] = useState<Transaction[]>([])
  const [error, setError] = useState<string | null>(null)
  const [ok, setOk] = useState<string | null>(null)
  const [mode, setMode] = useState<Mode>('deposit')
  const [amount, setAmount] = useState('')
  const [destination, setDestination] = useState('')
  const [description, setDescription] = useState('')
  const [busy, setBusy] = useState(false)
  // Aynı form gönderimi tekrarlanırsa aynı anahtar gider; başarılı olunca yenilenir.
  const idempotencyKey = useRef(crypto.randomUUID())

  const load = useCallback(async () => {
    try {
      const [a, t] = await Promise.all([
        http.get<Account>(`/accounts/${id}`),
        http.get<Paged<Transaction>>('/transactions', { params: { accountId: id, pageSize: 10 } }),
      ])
      setAccount(a.data); setTxs(t.data.items)
    } catch (e) { setError(errorMessage(e)) }
  }, [id])
  useEffect(() => { void load() }, [load])

  // Para yatırma / çekme / transfer bu formdan gider. Idempotency-Key, aynı butona iki kez basınca çift işlem yazılmasın diye.
  async function submit(e: FormEvent) {
    e.preventDefault()
    setBusy(true); setError(null); setOk(null)
    const body = mode === 'transfer'
      ? { sourceAccountId: id, destinationAccountNumber: destination, amount: Number(amount), description: description || null }
      : { accountId: id, amount: Number(amount), description: description || null }
    try {
      await http.post(`/transactions/${mode}`, body, { headers: { 'Idempotency-Key': idempotencyKey.current } })
      setOk('İşlem başarıyla tamamlandı.')
      setAmount(''); setDescription(''); setDestination('')
      idempotencyKey.current = crypto.randomUUID()
    } catch (err) {
      // Sunucu 422 ile "Failed" kaydı döndüyse işlem geçmişinde görünür; yeni deneme yeni anahtar ister.
      setError(errorMessage(err))
      if (typeof err === 'object' && err && 'response' in err && (err as { response?: { status?: number } }).response?.status === 422)
        idempotencyKey.current = crypto.randomUUID()
    } finally { setBusy(false); void load() }
  }

  // Hesabı aktif/pasif yapmak yalnızca Admin'e görünür. Pasif hesapta işlem butonu kilitlenir.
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
          {(Object.keys(titles) as Mode[]).map((m) => (
            <button type="button" key={m} onClick={() => { setMode(m); setError(null); setOk(null) }}
              className={m === mode ? 'btn' : 'btn-secondary'}>{titles[m]}</button>
          ))}
        </div>
        <ErrorBox message={error} /><SuccessBox message={ok} />
        <div className="grid gap-3 sm:grid-cols-3">
          {mode === 'transfer' && (
            <Field label="Alıcı hesap no (16 hane)">
              <input className="input font-mono" required pattern="\d{16}" maxLength={16} value={destination} onChange={(e) => setDestination(e.target.value)} />
            </Field>
          )}
          <Field label={`Tutar (${account.currency})`}>
            <input className="input" type="number" required min="0.01" step="0.01" value={amount} onChange={(e) => setAmount(e.target.value)} />
          </Field>
          <Field label="Açıklama (isteğe bağlı)">
            <input className="input" maxLength={250} value={description} onChange={(e) => setDescription(e.target.value)} />
          </Field>
        </div>
        <button className="btn" disabled={busy || !account.isActive}>{busy ? 'İşleniyor…' : titles[mode]}</button>
      </form>

      <div className="card">
        <h2 className="mb-3 font-semibold">Son işlemler</h2>
        <TransactionTable items={txs} />
      </div>
    </div>
  )
}
