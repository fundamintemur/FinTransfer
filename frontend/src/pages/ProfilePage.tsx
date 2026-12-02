import { useState, type FormEvent } from "react";
import { useNavigate } from "react-router-dom";
import { updateCustomer } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import { useSession } from "../auth/session.tsx";
import { publishToast } from "../components/toast.tsx";
import { Button, Card, Field, PageHeader, controlClass } from "../components/ui.tsx";
import { labelRole } from "../lib/format.ts";

export function ProfilePage() {
  const { user, replaceUser, logout } = useSession();
  const navigate = useNavigate();
  const [firstName, setFirstName] = useState(user?.firstName ?? "");
  const [lastName, setLastName] = useState(user?.lastName ?? "");
  const [pending, setPending] = useState(false);

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    if (!user) {
      return;
    }
    setPending(true);
    try {
      const updated = await updateCustomer(user.id, { firstName, lastName });
      replaceUser({ ...user, firstName: updated.firstName, lastName: updated.lastName });
      publishToast("ok", "Adınız güncellendi.");
    } catch (caught) {
      publishToast("err", readProblem(caught));
    } finally {
      setPending(false);
    }
  }

  async function signOut() {
    await logout();
    navigate("/giris", { replace: true });
  }

  if (!user) {
    return null;
  }

  return (
    <div className="max-w-xl">
      <PageHeader title="Profil" text="E-posta ve rol oturumdan gelir. Ad ve soyad güncellenebilir." />
      <Card>
        <dl className="mb-5 space-y-2 text-sm">
          <div className="flex justify-between gap-3"><dt className="text-ink-soft">E-posta</dt><dd>{user.email}</dd></div>
          <div className="flex justify-between gap-3"><dt className="text-ink-soft">Rol</dt><dd>{labelRole(user.role)}</dd></div>
        </dl>
        <form onSubmit={(event) => void onSubmit(event)} className="space-y-4">
          <Field label="Ad"><input className={controlClass} value={firstName} onChange={(event) => setFirstName(event.target.value)} required maxLength={100} /></Field>
          <Field label="Soyad"><input className={controlClass} value={lastName} onChange={(event) => setLastName(event.target.value)} required maxLength={100} /></Field>
          <div className="flex flex-wrap gap-2">
            <Button type="submit" disabled={pending}>{pending ? "Kaydediliyor…" : "Adı kaydet"}</Button>
            <Button tone="ghost" onClick={() => void signOut()}>Çıkış yap</Button>
          </div>
        </form>
      </Card>
    </div>
  );
}
