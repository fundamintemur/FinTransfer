import { useState, type FormEvent } from "react";
import { Navigate } from "react-router-dom";
import { useSession } from "../auth/session.tsx";
import { readProblem } from "../api/problem.ts";
import { Button, Field, controlClass } from "../components/ui.tsx";

export function LoginPage() {
  const { user, ready, login, register } = useSession();
  const [mode, setMode] = useState<"login" | "register">("login");
  const [firstName, setFirstName] = useState("");
  const [lastName, setLastName] = useState("");
  const [email, setEmail] = useState("");
  const [password, setPassword] = useState("");
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);

  if (!ready) {
    return <p className="p-8 text-sm text-ink-soft">Oturum kontrol ediliyor…</p>;
  }

  if (user) {
    return <Navigate to="/" replace />;
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    setError(null);
    try {
      if (mode === "login") {
        await login(email, password);
      } else {
        await register(firstName, lastName, email, password);
      }
    } catch (caught) {
      setError(readProblem(caught));
    } finally {
      setPending(false);
    }
  }

  return (
    <div className="grid min-h-screen lg:grid-cols-2">
      <section className="hidden flex-col justify-between bg-sidebar p-10 text-paper lg:flex">
        <div className="flex items-center gap-3">
          <span className="grid h-11 w-11 place-items-center rounded-2xl bg-brass font-display text-xl text-ink">FT</span>
          <p className="font-display text-2xl">FinTransfer</p>
        </div>
        <div>
          <p className="font-display text-5xl leading-tight">Paranın izi, iki satırda kalır.</p>
          <p className="mt-4 max-w-md text-paper/75">
            Yatırma, çekme ve transfer simülasyonu. Gerçek banka değildir. Her başarılı işlemde borç ile alacak eşit yazılır.
          </p>
        </div>
        <p className="text-sm text-paper/60">Müşteri parasını hareket ettirir. Operasyon müşteriyi yönetir.</p>
      </section>
      <section className="flex items-center justify-center px-4 py-10">
        <form onSubmit={(event) => void onSubmit(event)} className="w-full max-w-md rounded-3xl border border-line bg-card p-6 shadow-sm">
          <p className="text-xs font-semibold tracking-wide text-brass uppercase">Hesaba giriş</p>
          <h1 className="mt-2 font-display text-4xl">{mode === "login" ? "Tekrar hoş geldiniz" : "Yeni müşteri kaydı"}</h1>
          <div className="mt-5 grid grid-cols-2 rounded-xl bg-paper p-1 text-sm font-semibold">
            <button type="button" className={`rounded-lg py-2 ${mode === "login" ? "bg-card shadow-sm" : ""}`} onClick={() => setMode("login")}>
              Giriş
            </button>
            <button type="button" className={`rounded-lg py-2 ${mode === "register" ? "bg-card shadow-sm" : ""}`} onClick={() => setMode("register")}>
              Kayıt
            </button>
          </div>
          <div className="mt-5 space-y-4">
            {mode === "register" ? (
              <div className="grid gap-4 sm:grid-cols-2">
                <Field label="Ad">
                  <input className={controlClass} value={firstName} onChange={(event) => setFirstName(event.target.value)} required maxLength={100} />
                </Field>
                <Field label="Soyad">
                  <input className={controlClass} value={lastName} onChange={(event) => setLastName(event.target.value)} required maxLength={100} />
                </Field>
              </div>
            ) : null}
            <Field label="E-posta">
              <input className={controlClass} type="email" value={email} onChange={(event) => setEmail(event.target.value)} required autoComplete="username" />
            </Field>
            <Field label="Parola">
              <input className={controlClass} type="password" value={password} onChange={(event) => setPassword(event.target.value)} required minLength={mode === "register" ? 10 : 1} autoComplete={mode === "login" ? "current-password" : "new-password"} />
            </Field>
            {mode === "register" ? <p className="text-xs text-ink-soft">En az 10 karakter, bir harf ve bir rakam.</p> : null}
            {error ? <p className="rounded-xl bg-rose-soft px-3 py-2 text-sm text-rose">{error}</p> : null}
            <Button type="submit" disabled={pending}>
              {pending ? "Gönderiliyor…" : mode === "login" ? "Giriş yap" : "Kayıt ol"}
            </Button>
          </div>
        </form>
      </section>
    </div>
  );
}
