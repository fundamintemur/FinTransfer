import { useEffect, useState, type FormEvent } from "react";
import { Link } from "react-router-dom";
import { useSearchParams } from "react-router-dom";
import { listAccounts, transfer } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, TransactionDetail } from "../api/types.ts";
import { useSession } from "../auth/session.tsx";
import { publishToast } from "../components/toast.tsx";
import { Button, Card, ErrorBlock, Field, PageHeader, Spinner, controlClass } from "../components/ui.tsx";
import { formatMoney, normalizeAmount } from "../lib/format.ts";

type Draft = {
  accountId: string;
  destination: string;
  amount: string;
  note: string;
};

export function TransferPage() {
  const { user } = useSession();
  const [params] = useSearchParams();
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [draft, setDraft] = useState<Draft>({
    accountId: params.get("hesap") ?? "",
    destination: "",
    amount: "",
    note: "",
  });
  const [step, setStep] = useState<"form" | "confirm">("form");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [result, setResult] = useState<TransactionDetail | null>(null);

  function load() {
    setLoading(true);
    listAccounts()
      .then((next) => {
        const active = next.filter((account) => account.status === "Active");
        setAccounts(active);
        setDraft((current) => ({ ...current, accountId: current.accountId || active[0]?.id || "" }));
        setError(null);
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
  }, []);

  if (user?.role === "BackOffice") {
    return (
      <Card>
        <h1 className="font-display text-3xl">Transfer kapalı</h1>
        <p className="mt-2 text-sm text-ink-soft">Operasyon iki müşteri arasında para taşımaz.</p>
      </Card>
    );
  }

  const source = accounts.find((account) => account.id === draft.accountId);

  function review(event: FormEvent) {
    event.preventDefault();
    const normalized = normalizeAmount(draft.amount);
    if (!normalized || !/^FT-[A-Z0-9]+$/.test(draft.destination.trim())) {
      publishToast("err", "Tutar en fazla iki ondalık basamak içerebilir. Alıcı numarası FT- ile başlar.");
      return;
    }
    setDraft((current) => ({ ...current, amount: normalized, destination: current.destination.trim() }));
    setStep("confirm");
  }

  async function submit() {
    if (!source) {
      return;
    }
    setPending(true);
    try {
      const response = await transfer(source.id, draft.destination, draft.amount, crypto.randomUUID());
      setResult(response);
      setStep("form");
      setDraft((current) => ({ ...current, amount: "", note: "", destination: "" }));
      publishToast("ok", `${response.referenceNumber} ile transfer tamamlandı.`);
    } catch (caught) {
      publishToast("err", readProblem(caught));
    } finally {
      setPending(false);
    }
  }

  if (loading) {
    return <Spinner />;
  }

  if (error) {
    return <ErrorBlock message={error} onRetry={load} />;
  }

  return (
    <div>
      <PageHeader title="Para transferi" text="Önce bilgileri yazın, sonra onay ekranında kontrol edip gönderin." />
      <div className="mb-4 flex gap-2 text-sm font-semibold">
        <span className={step === "form" ? "text-brass" : "text-ink-soft"}>1. Bilgiler</span>
        <span className="text-ink-soft">/</span>
        <span className={step === "confirm" ? "text-brass" : "text-ink-soft"}>2. Onay</span>
      </div>
      {accounts.length === 0 ? (
        <Card><p className="text-sm">Aktif hesap yok. <Link className="font-semibold text-brass" to="/hesaplar">Hesap açın.</Link></p></Card>
      ) : step === "form" ? (
        <Card>
          <form onSubmit={review} className="grid gap-4 md:grid-cols-2">
            <Field label="Gönderen hesap">
              <select className={controlClass} value={draft.accountId} onChange={(event) => setDraft({ ...draft, accountId: event.target.value })}>
                {accounts.map((account) => (
                  <option key={account.id} value={account.id}>{account.name} · {account.accountNumber} · {formatMoney(account.balance)}</option>
                ))}
              </select>
            </Field>
            <Field label="Alıcı hesap numarası">
              <input className={controlClass} placeholder="FT-…" value={draft.destination} onChange={(event) => setDraft({ ...draft, destination: event.target.value.toUpperCase() })} required />
            </Field>
            <Field label="Tutar">
              <input className={controlClass} inputMode="decimal" placeholder="50,00" value={draft.amount} onChange={(event) => setDraft({ ...draft, amount: event.target.value })} required />
            </Field>
            <Field label="Açıklama">
              <input className={controlClass} maxLength={140} value={draft.note} onChange={(event) => setDraft({ ...draft, note: event.target.value })} placeholder="Kira, borç, hediye…" />
            </Field>
            <div className="md:col-span-2">
              <Button type="submit">Onay ekranına geç</Button>
            </div>
          </form>
        </Card>
      ) : (
        <Card>
          <h2 className="font-display text-3xl">Bu transferi onaylıyor musunuz?</h2>
          <p className="mt-2 text-sm text-ink-soft">Onaydan sonra para hareket eder. Bu bir simülasyondur.</p>
          <dl className="mt-5 space-y-3 text-sm">
            <Row label="Gönderen" value={source ? `${source.name} · ${source.accountNumber}` : ""} />
            <Row label="Alıcı" value={draft.destination} />
            <Row label="Tutar" value={formatMoney(draft.amount)} />
            <Row label="Açıklama" value={draft.note.trim() || "Yok"} />
          </dl>
          <p className="mt-4 text-xs text-ink-soft">Açıklama yalnız bu onay ekranındadır. Defter satırına yazılmaz.</p>
          <div className="mt-5 flex flex-wrap gap-2">
            <Button onClick={() => void submit()} disabled={pending}>{pending ? "Gönderiliyor…" : "Onayla ve gönder"}</Button>
            <Button tone="ghost" onClick={() => setStep("form")} disabled={pending}>Geri dön</Button>
          </div>
        </Card>
      )}
      {result ? (
        <Card className="mt-4">
          <p className="text-sm text-ink-soft">Son transfer</p>
          <p className="font-display text-2xl">{result.referenceNumber}</p>
          <p className="text-sm">{formatMoney(result.amount)} · borç ve alacak eşit yazıldı.</p>
        </Card>
      ) : null}
    </div>
  );
}

function Row({ label, value }: { label: string; value: string }) {
  return (
    <div className="flex justify-between gap-4 border-b border-line pb-2">
      <dt className="text-ink-soft">{label}</dt>
      <dd className="text-right font-semibold">{value}</dd>
    </div>
  );
}
