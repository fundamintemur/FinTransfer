import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { http, errorMessage, type AuthResponse } from '../api'
import { useAuth } from '../auth'
import { ErrorBox, Field } from '../components/ui'

export default function Register() {
  const { signIn } = useAuth()
  const [form, setForm] = useState({ firstName: '', lastName: '', email: '', phone: '', password: '' })
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)
  const updateField = (key: keyof typeof form) => (event: React.ChangeEvent<HTMLInputElement>) => setForm({ ...form, [key]: event.target.value })

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true); setError(null)
    try {
      const { data: session } = await http.post<AuthResponse>('/auth/register', { ...form, phone: form.phone || null })
      signIn(session)
    } catch (err) { setError(errorMessage(err)) } finally { setBusy(false) }
  }

  return (
    <div className="mx-auto mt-16 max-w-md">
      <form onSubmit={submit} className="card space-y-4">
        <h1 className="text-xl font-semibold">Kayıt ol</h1>
        <ErrorBox message={error} />
        <div className="grid grid-cols-2 gap-3">
          <Field label="Ad"><input className="input" required maxLength={100} value={form.firstName} onChange={updateField('firstName')} /></Field>
          <Field label="Soyad"><input className="input" required maxLength={100} value={form.lastName} onChange={updateField('lastName')} /></Field>
        </div>
        <Field label="E-posta"><input className="input" type="email" required value={form.email} onChange={updateField('email')} /></Field>
        <Field label="Telefon (isteğe bağlı)"><input className="input" maxLength={30} value={form.phone} onChange={updateField('phone')} /></Field>
        <Field label="Şifre (en az 8 karakter, harf ve rakam)"><input className="input" type="password" required minLength={8} autoComplete="new-password" value={form.password} onChange={updateField('password')} /></Field>
        <button className="btn w-full" disabled={busy}>{busy ? 'Kaydediliyor…' : 'Kayıt ol'}</button>
        <p className="text-center text-sm text-slate-500">Zaten hesabın var mı? <Link className="text-indigo-600" to="/login">Giriş yap</Link></p>
      </form>
    </div>
  )
}
