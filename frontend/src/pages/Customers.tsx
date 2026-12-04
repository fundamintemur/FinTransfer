import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { http, errorMessage, dateTime, type Customer, type Paged } from '../api'
import { ErrorBox, Field, Loading } from '../components/ui'

const emptyForm = { firstName: '', lastName: '', email: '', phone: '' }

export default function Customers() {
  const [customerPage, setCustomerPage] = useState<Paged<Customer> | null>(null)
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<string | null>(null)
  const [form, setForm] = useState(emptyForm)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    try { setCustomerPage((await http.get<Paged<Customer>>('/customers', { params: { page, pageSize: 15 } })).data) }
    catch (err) { setError(errorMessage(err)) }
  }, [page])
  useEffect(() => { void load() }, [load])

  const updateField = (key: keyof typeof form) => (event: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: event.target.value })

  async function submit(event: FormEvent) {
    event.preventDefault(); setError(null)
    const body = { ...form, phone: form.phone || null }
    try {
      if (editing) await http.put(`/customers/${editing}`, body); else await http.post('/customers', body)
      setForm(emptyForm); setEditing(null); await load()
    } catch (err) { setError(errorMessage(err)) }
  }

  return (
    <div className="space-y-4">
      <h1 className="text-xl font-semibold">Müşteriler</h1>
      <ErrorBox message={error} />
      <form onSubmit={submit} className="card grid gap-3 sm:grid-cols-5 sm:items-end">
        <Field label="Ad"><input className="input" required value={form.firstName} onChange={updateField('firstName')} /></Field>
        <Field label="Soyad"><input className="input" required value={form.lastName} onChange={updateField('lastName')} /></Field>
        <Field label="E-posta"><input className="input" type="email" required value={form.email} onChange={updateField('email')} /></Field>
        <Field label="Telefon"><input className="input" value={form.phone} onChange={updateField('phone')} /></Field>
        <div className="flex gap-2">
          <button className="btn">{editing ? 'Güncelle' : 'Ekle'}</button>
          {editing && <button type="button" className="btn-secondary" onClick={() => { setEditing(null); setForm(emptyForm) }}>Vazgeç</button>}
        </div>
      </form>
      <div className="card overflow-x-auto">
        {customerPage === null ? <Loading /> : (
          <table className="min-w-full divide-y divide-slate-200">
            <thead><tr><th className="th">Ad Soyad</th><th className="th">E-posta</th><th className="th">Telefon</th><th className="th">Kayıt</th><th className="th">ID</th><th /></tr></thead>
            <tbody className="divide-y divide-slate-100">
              {customerPage.items.map((customer) => (
                <tr key={customer.id}>
                  <td className="td">{customer.firstName} {customer.lastName}</td><td className="td">{customer.email}</td><td className="td">{customer.phone ?? '—'}</td>
                  <td className="td">{dateTime(customer.createdAt)}</td><td className="td font-mono text-xs">{customer.id}</td>
                  <td className="td"><button className="btn-secondary" onClick={() => { setEditing(customer.id); setForm({ firstName: customer.firstName, lastName: customer.lastName, email: customer.email, phone: customer.phone ?? '' }) }}>Düzenle</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        {customerPage && (
          <div className="mt-4 flex items-center justify-end gap-2 text-sm">
            <button className="btn-secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Önceki</button>
            <span>{page} / {Math.max(customerPage.totalPages, 1)}</span>
            <button className="btn-secondary" disabled={page >= customerPage.totalPages} onClick={() => setPage(page + 1)}>Sonraki</button>
          </div>
        )}
      </div>
    </div>
  )
}
