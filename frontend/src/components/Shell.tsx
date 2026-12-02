import { useState } from "react";
import { NavLink, Outlet, useNavigate } from "react-router-dom";
import { useSession } from "../auth/session.tsx";
import { fullName, labelRole } from "../lib/format.ts";

const customerLinks = [
  ["/", "Panel"],
  ["/hesaplar", "Hesaplarım"],
  ["/yatirma", "Para yatırma"],
  ["/cekme", "Para çekme"],
  ["/transfer", "Para transferi"],
  ["/gecmis", "İşlem geçmişi"],
  ["/raporlar", "Raporlama"],
  ["/profil", "Profil"],
] as const;

const officeLinks = [
  ["/", "Panel"],
  ["/musteriler", "Müşteri yönetimi"],
  ["/hesaplar", "Hesaplar"],
  ["/gecmis", "İşlem geçmişi"],
  ["/raporlar", "Raporlama"],
  ["/profil", "Profil"],
] as const;

export function Shell() {
  const { user, logout } = useSession();
  const navigate = useNavigate();
  const [open, setOpen] = useState(false);
  const links = user?.role === "BackOffice" ? officeLinks : customerLinks;

  async function signOut() {
    await logout();
    navigate("/giris", { replace: true });
  }

  return (
    <div className="min-h-screen lg:grid lg:grid-cols-[16.5rem_1fr]">
      <aside className={`${open ? "fixed inset-0 z-30 flex" : "hidden"} bg-ink/40 lg:static lg:flex lg:bg-transparent`}>
        <div className="flex w-72 flex-col bg-sidebar text-paper lg:w-auto lg:min-h-screen">
          <div className="flex items-center gap-3 px-5 py-6">
            <span className="grid h-10 w-10 place-items-center rounded-2xl bg-brass font-display text-lg text-ink">FT</span>
            <div>
              <p className="font-display text-xl leading-none">FinTransfer</p>
              <p className="mt-1 text-xs text-paper/70">Simülasyon kasası</p>
            </div>
          </div>
          <nav className="flex flex-1 flex-col gap-1 px-3">
            {links.map(([to, label]) => (
              <NavLink
                key={to}
                to={to}
                end={to === "/"}
                onClick={() => setOpen(false)}
                className={({ isActive }) =>
                  `rounded-xl px-3 py-2.5 text-sm font-medium ${isActive ? "bg-white/15 text-white" : "text-paper/75 hover:bg-white/10"}`
                }
              >
                {label}
              </NavLink>
            ))}
          </nav>
          <div className="m-3 rounded-2xl bg-white/10 p-3 text-sm">
            <p className="font-semibold">{user ? fullName(user.firstName, user.lastName) : ""}</p>
            <p className="text-paper/70">{user ? labelRole(user.role) : ""}</p>
            <button type="button" className="mt-3 text-brass-soft" onClick={() => void signOut()}>
              Çıkış yap
            </button>
          </div>
        </div>
        <button type="button" className="flex-1 lg:hidden" aria-label="Menüyü kapat" onClick={() => setOpen(false)} />
      </aside>
      <div className="min-w-0">
        <header className="flex items-center justify-between border-b border-line bg-card/80 px-4 py-3 lg:hidden">
          <button type="button" className="rounded-xl border border-line px-3 py-2 text-sm" onClick={() => setOpen(true)}>
            Menü
          </button>
          <p className="font-display text-lg">FinTransfer</p>
        </header>
        <main className="mx-auto w-full max-w-6xl px-4 py-6 sm:px-6">
          <Outlet />
        </main>
      </div>
    </div>
  );
}
