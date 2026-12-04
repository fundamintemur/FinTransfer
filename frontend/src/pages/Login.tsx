import { useState, type FormEvent } from 'react'
import { Link } from 'react-router-dom'
import { http, errorMessage, type AuthResponse } from '../api'
import { useAuth } from '../auth'
import { ErrorBox, Field } from '../components/ui'

export default function Login() {
  const { signIn } = useAuth()
  const [email, setEmail] = useState('')
  const [password, setPassword] = useState('')
  const [error, setError] = useState<string | null>(null)
  const [busy, setBusy] = useState(false)

  async function submit(event: FormEvent) {
    event.preventDefault()
    setBusy(true); setError(null)
    try {
      const { data: session } = await http.post<AuthResponse>('/auth/login', { email, password })
      signIn(session)
    } catch (err) { setError(errorMessage(err)) } finally { setBusy(false) }
  }

  return (
    <div className="mx-auto mt-24 max-w-sm">
      <form onSubmit={submit} className="card space-y-4">
        <p className="text-center font-semibold text-indigo-700">FinTransfer</p>
        <h1 className="text-xl font-semibold">Giriş yap</h1>
        <ErrorBox message={error} />
        <Field label="E-posta"><input className="input" type="email" required autoComplete="username" value={email} onChange={(event) => setEmail(event.target.value)} /></Field>
        <Field label="Şifre"><input className="input" type="password" required autoComplete="current-password" value={password} onChange={(event) => setPassword(event.target.value)} /></Field>
        <button className="btn w-full" disabled={busy}>{busy ? 'Giriş yapılıyor…' : 'Giriş yap'}</button>
        <p className="text-center text-sm text-slate-500">Hesabın yok mu? <Link className="text-indigo-600" to="/register">Kayıt ol</Link></p>
      </form>
    </div>
  )
}
