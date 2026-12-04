import { useEffect, useState } from 'react'
import { http, errorMessage, type Paged, type Transaction } from '../api'
import TransactionTable from '../components/TransactionTable'
import { ErrorBox, Field, Loading } from '../components/ui'

// Boş bırakılan filtre alanları API'ye gönderilmez.
export default function Transactions() {
  const emptyFilters = { type: '', status: '', from: '', to: '', minAmount: '', maxAmount: '', sortBy: 'date', sortDirection: 'desc' }
  const [filters, setFilters] = useState(emptyFilters)
  const [page, setPage] = useState(1)
  const [transactionPage, setTransactionPage] = useState<Paged<Transaction> | null>(null)
  const [error, setError] = useState<string | null>(null)

  useEffect(() => {
    let cancelled = false
    const params: Record<string, string | number> = { page, pageSize: 15, sortBy: filters.sortBy, sortDirection: filters.sortDirection }
    if (filters.type) params.type = filters.type
    if (filters.status) params.status = filters.status
    // Tarih aralığı kullanıcının yerel gününe göre gönderilir; bitiş günü dahildir.
    if (filters.from) params.from = new Date(`${filters.from}T00:00:00`).toISOString()
    if (filters.to) { const end = new Date(`${filters.to}T00:00:00`); end.setDate(end.getDate() + 1); params.to = end.toISOString() }
    if (filters.minAmount) params.minAmount = filters.minAmount
    if (filters.maxAmount) params.maxAmount = filters.maxAmount
    http.get<Paged<Transaction>>('/transactions', { params })
      .then((response) => { if (!cancelled) { setTransactionPage(response.data); setError(null) } })
      .catch((err) => { if (!cancelled) setError(errorMessage(err)) })
    return () => { cancelled = true }
  }, [filters, page])

  const updateFilter = (key: keyof typeof filters) => (event: React.ChangeEvent<HTMLSelectElement | HTMLInputElement>) => {
    setPage(1); setFilters({ ...filters, [key]: event.target.value })
  }

  return (
    <div className="space-y-4">
      <h1 className="text-xl font-semibold">İşlem geçmişi</h1>
      <div className="card space-y-3">
        <div className="grid gap-3 sm:grid-cols-2 lg:grid-cols-4">
          <Field label="Tür"><select className="input" value={filters.type} onChange={updateFilter('type')}>
            <option value="">Tümü</option><option value="Deposit">Para yatırma</option><option value="Withdraw">Para çekme</option><option value="Transfer">Transfer</option></select></Field>
          <Field label="Durum"><select className="input" value={filters.status} onChange={updateFilter('status')}>
            <option value="">Tümü</option><option value="Completed">Başarılı</option><option value="Failed">Başarısız</option></select></Field>
          <Field label="Başlangıç"><input className="input" type="date" value={filters.from} onChange={updateFilter('from')} /></Field>
          <Field label="Bitiş"><input className="input" type="date" value={filters.to} onChange={updateFilter('to')} /></Field>
          <Field label="Min tutar"><input className="input" type="number" min="0" step="0.01" placeholder="—" value={filters.minAmount} onChange={updateFilter('minAmount')} /></Field>
          <Field label="Max tutar"><input className="input" type="number" min="0" step="0.01" placeholder="—" value={filters.maxAmount} onChange={updateFilter('maxAmount')} /></Field>
          <Field label="Sırala"><select className="input" value={filters.sortBy} onChange={updateFilter('sortBy')}>
            <option value="date">Tarih</option><option value="amount">Tutar</option></select></Field>
          <Field label="Yön"><select className="input" value={filters.sortDirection} onChange={updateFilter('sortDirection')}>
            <option value="desc">Azalan</option><option value="asc">Artan</option></select></Field>
        </div>
        <div>
          <button type="button" className="btn-secondary" onClick={() => { setPage(1); setFilters(emptyFilters) }}>Filtreleri temizle</button>
        </div>
      </div>
      <ErrorBox message={error} />
      <div className="card">
        {transactionPage === null ? <Loading /> : <TransactionTable items={transactionPage.items} />}
        {transactionPage && (
          <div className="mt-4 flex items-center justify-between text-sm text-slate-600">
            <span>Toplam {transactionPage.totalCount} kayıt</span>
            <div className="flex items-center gap-2">
              <button className="btn-secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Önceki</button>
              <span>{page} / {Math.max(transactionPage.totalPages, 1)}</span>
              <button className="btn-secondary" disabled={page >= transactionPage.totalPages} onClick={() => setPage(page + 1)}>Sonraki</button>
            </div>
          </div>
        )}
      </div>
    </div>
  )
}
