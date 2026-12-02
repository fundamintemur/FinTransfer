import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { changeAccountStatus, createAccount, listAccounts, listCustomers } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, Customer } from "../api/types.ts";
import { useSession } from "../auth/session.tsx";
import { publishToast } from "../components/toast.tsx";
import { Button, Card, EmptyBlock, ErrorBlock, Field, PageHeader, Spinner, StatusPill, controlClass } from "../components/ui.tsx";
import { formatMoney, formatWhen } from "../lib/format.ts";

export function AccountsPage() {
  const { user } = useSession();
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [customers, setCustomers] = useState<Customer[]>([]);
  const [name, setName] = useState("Vadesiz");
  const [customerId, setCustomerId] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const office = user?.role === "BackOffice";

  function load() {
    setLoading(true);
    setError(null);
    const accountsRequest = listAccounts();
    const customersRequest = office ? listCustomers() : Promise.resolve([]);
    Promise.all([accountsRequest, customersRequest])
      .then(([nextAccounts, nextCustomers]) => {
        setAccounts(nextAccounts);
        setCustomers(nextCustomers.filter((item) => item.role === "Customer" && item.isActive));
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
  }, [office]);

  async function onCreate(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    try {
      const created = await createAccount(name.trim(), office ? customerId : undefined);
      setAccounts((current) => [...current, created]);
      publishToast("ok", `${created.accountNumber} açıldı.`);
    } catch (caught) {
      publishToast("err", readProblem(caught));
    } finally {
      setPending(false);
    }
  }

  async function toggle(account: Account) {
    const next = account.status === "Active" ? "Passive" : "Active";
    try {
      const updated = await changeAccountStatus(account.id, next);
      setAccounts((current) => current.map((item) => (item.id === updated.id ? updated : item)));
      publishToast("ok", `${updated.accountNumber} artık ${next === "Active" ? "aktif" : "pasif"}.`);
    } catch (caught) {
      publishToast("err", readProblem(caught));
    }
  }

  if (loading) {
    return <Spinner label="Hesaplar yükleniyor" />;
  }

  if (error) {
    return <ErrorBlock message={error} onRetry={load} />;
  }

  return (
    <div>
      <PageHeader title={office ? "Hesaplar" : "Hesaplarım"} text="Bir müşterinin birden fazla vadesiz hesabı olabilir. Bakiye kuruşuna kadar string olarak gelir." />
      <Card className="mb-4">
        <form onSubmit={(event) => void onCreate(event)} className="grid gap-4 md:grid-cols-[1fr_1fr_auto] md:items-end">
          <Field label="Hesap adı">
            <input className={controlClass} value={name} onChange={(event) => setName(event.target.value)} maxLength={80} required />
          </Field>
          {office ? (
            <Field label="Müşteri">
              <select className={controlClass} value={customerId} onChange={(event) => setCustomerId(event.target.value)} required>
                <option value="">Müşteri seçin</option>
                {customers.map((customer) => (
                  <option key={customer.id} value={customer.id}>{customer.firstName} {customer.lastName}</option>
                ))}
              </select>
            </Field>
          ) : <span />}
          <Button type="submit" disabled={pending}>{pending ? "Açılıyor…" : "Yeni hesap aç"}</Button>
        </form>
      </Card>
      {accounts.length === 0 ? (
        <EmptyBlock title="Açık hesap yok" text="Yukarıdan bir ad vererek ilk hesabı açın." />
      ) : (
        <div className="grid gap-4 md:grid-cols-2">
          {accounts.map((account) => (
            <Card key={account.id}>
              <div className="flex items-start justify-between gap-3">
                <div>
                  <p className="text-sm text-ink-soft">{account.name}</p>
                  <p className="font-display text-3xl">{formatMoney(account.balance)}</p>
                  <p className="mt-1 font-medium">{account.accountNumber}</p>
                  <p className="text-xs text-ink-soft">{formatWhen(account.createdAt)}</p>
                </div>
                <StatusPill value={account.status} />
              </div>
              <div className="mt-4 flex flex-wrap gap-2">
                <Link to={`/hesaplar/${account.id}`} className="rounded-xl bg-ink px-4 py-2.5 text-sm font-semibold text-paper">Detay</Link>
                <Button tone="ghost" onClick={() => void toggle(account)}>{account.status === "Active" ? "Pasifleştir" : "Aktifleştir"}</Button>
              </div>
            </Card>
          ))}
        </div>
      )}
    </div>
  );
}
