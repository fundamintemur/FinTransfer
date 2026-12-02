import { useEffect, useMemo, useState, type FormEvent } from "react";
import { createCustomer, listCustomerAccounts, listCustomers, updateCustomer } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, Customer } from "../api/types.ts";
import { publishToast } from "../components/toast.tsx";
import { Button, Card, EmptyBlock, ErrorBlock, Field, PageHeader, Spinner, StatusPill, controlClass } from "../components/ui.tsx";
import { formatMoney, formatWhen } from "../lib/format.ts";

export function CustomersPage() {
  const [customers, setCustomers] = useState<Customer[]>([]);
  const [query, setQuery] = useState("");
  const [selected, setSelected] = useState<Customer | null>(null);
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [form, setForm] = useState({ firstName: "", lastName: "", email: "", password: "" });
  const [edit, setEdit] = useState({ firstName: "", lastName: "" });
  const [pending, setPending] = useState(false);

  function load() {
    setLoading(true);
    listCustomers()
      .then(setCustomers)
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
  }, []);

  const visible = useMemo(() => {
    const needle = query.trim().toLocaleLowerCase("tr");
    return customers.filter((customer) => {
      const haystack = `${customer.firstName} ${customer.lastName} ${customer.email}`.toLocaleLowerCase("tr");
      return haystack.includes(needle);
    });
  }, [customers, query]);

  async function openCustomer(customer: Customer) {
    setSelected(customer);
    setEdit({ firstName: customer.firstName, lastName: customer.lastName });
    try {
      setAccounts(await listCustomerAccounts(customer.id));
    } catch (caught) {
      publishToast("err", readProblem(caught));
      setAccounts([]);
    }
  }

  async function onCreate(event: FormEvent) {
    event.preventDefault();
    setPending(true);
    try {
      const created = await createCustomer(form);
      setCustomers((current) => [created, ...current]);
      setForm({ firstName: "", lastName: "", email: "", password: "" });
      publishToast("ok", `${created.firstName} ${created.lastName} oluşturuldu.`);
    } catch (caught) {
      publishToast("err", readProblem(caught));
    } finally {
      setPending(false);
    }
  }

  async function saveName(event: FormEvent) {
    event.preventDefault();
    if (!selected) {
      return;
    }
    try {
      const updated = await updateCustomer(selected.id, { firstName: edit.firstName, lastName: edit.lastName, isActive: selected.isActive });
      setCustomers((current) => current.map((item) => (item.id === updated.id ? updated : item)));
      setSelected(updated);
      publishToast("ok", "Müşteri adı güncellendi.");
    } catch (caught) {
      publishToast("err", readProblem(caught));
    }
  }

  async function setActive(isActive: boolean) {
    if (!selected) {
      return;
    }
    try {
      const updated = await updateCustomer(selected.id, { firstName: selected.firstName, lastName: selected.lastName, isActive });
      setCustomers((current) => current.map((item) => (item.id === updated.id ? updated : item)));
      setSelected(updated);
      publishToast("ok", isActive ? "Müşteri yeniden aktif." : "Müşteri pasifleştirildi.");
    } catch (caught) {
      publishToast("err", readProblem(caught));
    }
  }

  if (loading) {
    return <Spinner label="Müşteriler yükleniyor" />;
  }

  if (error) {
    return <ErrorBlock message={error} onRetry={load} />;
  }

  return (
    <div className="grid gap-4 xl:grid-cols-[minmax(0,1.2fr)_minmax(0,0.8fr)]">
      <div>
        <PageHeader title="Müşteri yönetimi" text="Liste, arama, oluşturma, ad güncelleme ve pasifleştirme. Sistem kasası bu listede yoktur." />
        <Card className="mb-4">
          <Field label="Ara">
            <input className={controlClass} value={query} onChange={(event) => setQuery(event.target.value)} placeholder="Ad veya e-posta" />
          </Field>
        </Card>
        {visible.length === 0 ? <EmptyBlock title="Müşteri yok" text="Aramayı temizleyin veya yeni müşteri açın." /> : (
          <Card>
            <ul className="divide-y divide-line">
              {visible.map((customer) => (
                <li key={customer.id}>
                  <button type="button" className="flex w-full items-center justify-between gap-3 py-3 text-left" onClick={() => void openCustomer(customer)}>
                    <span>
                      <span className="block font-semibold">{customer.firstName} {customer.lastName}</span>
                      <span className="text-sm text-ink-soft">{customer.email}</span>
                    </span>
                    <StatusPill value={customer.isActive ? "Active" : "Passive"} />
                  </button>
                </li>
              ))}
            </ul>
          </Card>
        )}
      </div>
      <div className="space-y-4">
        <Card>
          <h2 className="mb-3 font-semibold">Yeni müşteri</h2>
          <form onSubmit={(event) => void onCreate(event)} className="space-y-3">
            <div className="grid gap-3 sm:grid-cols-2">
              <Field label="Ad"><input className={controlClass} required maxLength={100} value={form.firstName} onChange={(event) => setForm({ ...form, firstName: event.target.value })} /></Field>
              <Field label="Soyad"><input className={controlClass} required maxLength={100} value={form.lastName} onChange={(event) => setForm({ ...form, lastName: event.target.value })} /></Field>
            </div>
            <Field label="E-posta"><input className={controlClass} type="email" required value={form.email} onChange={(event) => setForm({ ...form, email: event.target.value })} /></Field>
            <Field label="Parola"><input className={controlClass} type="password" required minLength={10} value={form.password} onChange={(event) => setForm({ ...form, password: event.target.value })} /></Field>
            <Button type="submit" disabled={pending}>{pending ? "Kaydediliyor…" : "Müşteri oluştur"}</Button>
          </form>
        </Card>
        {selected ? (
          <Card>
            <h2 className="font-semibold">{selected.firstName} {selected.lastName}</h2>
            <p className="text-sm text-ink-soft">{selected.email} · {formatWhen(selected.createdAt)}</p>
            <form onSubmit={(event) => void saveName(event)} className="mt-4 space-y-3">
              <div className="grid gap-3 sm:grid-cols-2">
                <Field label="Ad"><input className={controlClass} value={edit.firstName} onChange={(event) => setEdit({ ...edit, firstName: event.target.value })} required /></Field>
                <Field label="Soyad"><input className={controlClass} value={edit.lastName} onChange={(event) => setEdit({ ...edit, lastName: event.target.value })} required /></Field>
              </div>
              <div className="flex flex-wrap gap-2">
                <Button type="submit">Adı güncelle</Button>
                {selected.isActive ? <Button tone="danger" onClick={() => void setActive(false)}>Pasifleştir</Button> : <Button tone="ghost" onClick={() => void setActive(true)}>Yeniden aktifleştir</Button>}
              </div>
            </form>
            <h3 className="mt-5 font-semibold">Hesapları</h3>
            {accounts.length === 0 ? <p className="mt-2 text-sm text-ink-soft">Bu müşterinin hesabı yok.</p> : (
              <ul className="mt-2 space-y-2 text-sm">
                {accounts.map((account) => (
                  <li key={account.id} className="flex items-center justify-between rounded-xl bg-paper px-3 py-2">
                    <span>{account.accountNumber}<span className="block text-xs text-ink-soft">{account.name}</span></span>
                    <span className="text-right">{formatMoney(account.balance)}<span className="block"><StatusPill value={account.status} /></span></span>
                  </li>
                ))}
              </ul>
            )}
          </Card>
        ) : null}
      </div>
    </div>
  );
}
