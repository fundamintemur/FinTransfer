import { Link } from "react-router-dom";

export function NotFoundPage() {
  return (
    <div className="mx-auto max-w-lg py-16">
      <p className="text-xs font-semibold tracking-wide text-brass uppercase">404</p>
      <h1 className="mt-2 font-display text-4xl">Bu sayfa yok</h1>
      <p className="mt-2 text-sm text-ink-soft">Adres panel, hesaplar, transfer veya raporlardan birine ait değil.</p>
      <Link to="/" className="mt-5 inline-block rounded-xl bg-ink px-4 py-2.5 text-sm font-semibold text-paper">Panele dön</Link>
    </div>
  );
}
