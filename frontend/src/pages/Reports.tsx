import { useEffect, useState } from 'react'
import { http, errorMessage, money, type Account, type AccountReport, type PeriodReport } from '../api'
import { ErrorBox, Field, Loading } from '../components/ui'

type Kind = 'daily' | 'weekly' | 'month' | 'account'
const kindLabels: Record<Kind, string> = { daily: 'Günlük', weekly: 'Haftalık', month: 'Aylık', account: 'Hesap bazında' }
const today = () => new Date().toLocaleDateString('sv-SE') // yyyy-MM-dd

export default function Reports() {
  const [kind, setKind] = useState<Kind>('daily')
  const [date, setDate] = useState(today())
  const [accounts, setAccounts] = useState<Account[]>([])
  const [accountId, setAccountId] = useState('')
  const [report, setReport] = useState<PeriodReport | AccountReport | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    http.get<Account[]>('/accounts').then((response) => { setAccounts(response.data); setAccountId((id) => id || response.data[0]?.id || '') }).catch(() => {})
  }, [])

  useEffect(() => {
    let cancelled = false
    if (kind === 'account' && !accountId) { setReport(null); return }
    const reportRequest = kind === 'account'
      ? http.get<AccountReport>(`/reports/accounts/${accountId}`, { params: { to: date, from: date.slice(0, 8) + '01' } })
      : http.get<PeriodReport>(`/reports/${kind}`, { params: { date } })
    reportRequest.then((response) => { if (!cancelled) { setReport(response.data); setError(null) } })
      .catch((err) => { if (!cancelled) setError(errorMessage(err)) })
    return () => { cancelled = true }
  }, [kind, date, accountId])

  return (
    <div className="space-y-4">
      <h1 className="text-xl font-semibold">Finansal raporlar</h1>
      <div className="card flex flex-wrap items-end gap-3">
        <div className="flex gap-2">
          {(Object.keys(kindLabels) as Kind[]).map((reportKind) => (
            <button key={reportKind} className={reportKind === kind ? 'btn' : 'btn-secondary'} onClick={() => setKind(reportKind)}>{kindLabels[reportKind]}</button>
          ))}
        </div>
        <Field label={kind === 'account' ? 'Bitiş tarihi (ay başından itibaren)' : 'Tarih'}>
          <input className="input" type="date" value={date} onChange={(event) => event.target.value && setDate(event.target.value)} />
        </Field>
        {kind === 'account' && (
          <Field label="Hesap">
            <select className="input" value={accountId} onChange={(event) => setAccountId(event.target.value)}>
              {accounts.map((account) => <option key={account.id} value={account.id}>{account.accountNumber} ({account.currency})</option>)}
            </select>
          </Field>
        )}
      </div>
      <ErrorBox message={error} />
      {!report ? <Loading /> : (
        <div className="space-y-3">
          <p className="text-sm text-slate-500">{report.startDate} – {report.endDate} · {report.timeZone}</p>
          <div className="grid gap-4 sm:grid-cols-2">
            <Stat title="Başarılı işlem" value={report.summary.successfulCount} />
            <Stat title="Başarısız işlem" value={report.summary.failedCount} />
          </div>
          {report.summary.totals.length === 0 && <p className="text-sm text-slate-500">Bu dönemde işlem yok.</p>}
          {report.summary.totals.map((t) => (
            <div key={t.currency} className="card grid gap-4 sm:grid-cols-4">
              <Stat title={`Toplam giriş (${t.currency})`} value={money(t.totalInflow, t.currency)} tone="text-emerald-600" />
              <Stat title="Toplam çıkış" value={money(t.totalOutflow, t.currency)} tone="text-red-600" />
              <Stat title="Net akış" value={money(t.netFlow, t.currency)} />
              <Stat title="İç transfer hacmi" value={money(t.internalTransferVolume, t.currency)} />
            </div>
          ))}
          <p className="text-xs text-slate-500">Her transfer tek kayıt olarak sayılır; iki hesabınız arasındaki transferler giriş/çıkışa değil iç transfer hacmine yazılır.</p>
        </div>
      )}
    </div>
  )
}

function Stat({ title, value, tone = '' }: { title: string; value: string | number; tone?: string }) {
  return <div className="card"><div className="text-xs text-slate-500">{title}</div><div className={`mt-1 text-xl font-semibold tabular-nums ${tone}`}>{value}</div></div>
}
