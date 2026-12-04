import { dateTime, money, type Transaction } from '../api'
import { StatusBadge, typeLabel } from './ui'

export default function TransactionTable({ items }: { items: Transaction[] }) {
  if (items.length === 0) return <p className="py-6 text-center text-sm text-slate-500">Kayıt bulunamadı.</p>
  return (
    <div className="overflow-x-auto">
      <table className="min-w-full divide-y divide-slate-200">
        <thead>
          <tr>
            <th className="th">Tarih</th><th className="th">İşlem no</th><th className="th">Tür</th>
            <th className="th">Kaynak → Hedef</th><th className="th text-right">Tutar</th><th className="th">Durum</th>
          </tr>
        </thead>
        <tbody className="divide-y divide-slate-100">
          {items.map((tx) => (
            <tr key={tx.id} title={tx.failureReason ?? tx.description ?? ''}>
              <td className="td whitespace-nowrap">{dateTime(tx.createdAt)}</td>
              <td className="td font-mono text-xs">{tx.referenceNumber}</td>
              <td className="td">{typeLabel[tx.type]}</td>
              <td className="td font-mono text-xs">{tx.sourceAccountNumber ?? '—'} → {tx.destinationAccountNumber ?? '—'}</td>
              <td className="td text-right tabular-nums">{money(tx.amount, tx.currency)}</td>
              <td className="td">
                <StatusBadge status={tx.status} />
                {tx.failureReason && <div className="mt-0.5 text-xs text-red-600">{tx.failureReason}</div>}
              </td>
            </tr>
          ))}
        </tbody>
      </table>
    </div>
  )
}
