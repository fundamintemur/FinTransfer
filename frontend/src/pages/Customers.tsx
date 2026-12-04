import { useCallback, useEffect, useState, type FormEvent } from 'react'
import { http, errorMessage, dateTime, type Customer, type Paged } from '../api'
import { ErrorBox, Field, Loading } from '../components/ui'

const empty = { firstName: '', lastName: '', email: '', phone: '' }

export default function Customers() {
  const [data, setData] = useState<Paged<Customer> | null>(null)
  const [page, setPage] = useState(1)
  const [editing, setEditing] = useState<string | null>(null)
  const [form, setForm] = useState(empty)
  const [error, setError] = useState<string | null>(null)

  const load = useCallback(async () => {
    try { setData((await http.get<Paged<Customer>>('/customers', { params: { page, pageSize: 15 } })).data) }
    catch (e) { setError(errorMessage(e)) }
  }, [page])
  useEffect(() => { void load() }, [load])

  const set = (key: keyof typeof form) => (e: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: e.target.value })

  async function submit(e: FormEvent) {
    e.preventDefault(); setError(null)
    const body = { ...form, phone: form.phone || null }
    try {
      if (editing) await http.put(`/customers/${editing}`, body); else await http.post('/customers', body)
      setForm(empty); setEditing(null); await load()
    } catch (err) { setError(errorMessage(err)) }
  }

  return (
    <div className="space-y-4">
      <h1 className="text-xl font-semibold">Müşteriler</h1>
      <ErrorBox message={error} />
      <form onSubmit={submit} className="card grid gap-3 sm:grid-cols-5 sm:items-end">
        <Field label="Ad"><input className="input" required value={form.firstName} onChange={set('firstName')} /></Field>
        <Field label="Soyad"><input className="input" required value={form.lastName} onChange={set('lastName')} /></Field>
        <Field label="E-posta"><input className="input" type="email" required value={form.email} onChange={set('email')} /></Field>
        <Field label="Telefon"><input className="input" value={form.phone} onChange={set('phone')} /></Field>
        <div className="flex gap-2">
          <button className="btn">{editing ? 'Güncelle' : 'Ekle'}</button>
          {editing && <button type="button" className="btn-secondary" onClick={() => { setEditing(null); setForm(empty) }}>Vazgeç</button>}
        </div>
      </form>
      <div className="card overflow-x-auto">
        {data === null ? <Loading /> : (
          <table className="min-w-full divide-y divide-slate-200">
            <thead><tr><th className="th">Ad Soyad</th><th className="th">E-posta</th><th className="th">Telefon</th><th className="th">Kayıt</th><th className="th">ID</th><th /></tr></thead>
            <tbody className="divide-y divide-slate-100">
              {data.items.map((c) => (
                <tr key={c.id}>
                  <td className="td">{c.firstName} {c.lastName}</td><td className="td">{c.email}</td><td className="td">{c.phone ?? '—'}</td>
                  <td className="td">{dateTime(c.createdAt)}</td><td className="td font-mono text-xs">{c.id}</td>
                  <td className="td"><button className="btn-secondary" onClick={() => { setEditing(c.id); setForm({ firstName: c.firstName, lastName: c.lastName, email: c.email, phone: c.phone ?? '' }) }}>Düzenle</button></td>
                </tr>
              ))}
            </tbody>
          </table>
        )}
        {data && (
          <div className="mt-4 flex items-center justify-end gap-2 text-sm">
            <button className="btn-secondary" disabled={page <= 1} onClick={() => setPage(page - 1)}>Önceki</button>
            <span>{page} / {Math.max(data.totalPages, 1)}</span>
            <button className="btn-secondary" disabled={page >= data.totalPages} onClick={() => setPage(page + 1)}>Sonraki</button>
          </div>
        )}
      </div>
    </div>
  )
}
