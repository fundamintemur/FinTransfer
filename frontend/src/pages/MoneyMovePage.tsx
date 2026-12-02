import { useEffect, useState, type FormEvent } from "react";
import { Link, useSearchParams } from "react-router-dom";
import { deposit, listAccounts, withdraw } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, TransactionDetail } from "../api/types.ts";
import { useSession } from "../auth/session.tsx";
import { publishToast } from "../components/toast.tsx";
import { Button, Card, ErrorBlock, Field, PageHeader, Spinner, controlClass } from "../components/ui.tsx";
import { formatMoney, normalizeAmount } from "../lib/format.ts";

export function DepositPage() {
  return <MoneyMovePage mode="deposit" />;
}

export function WithdrawPage() {
  return <MoneyMovePage mode="withdraw" />;
}

function MoneyMovePage({ mode }: { mode: "deposit" | "withdraw" }) {
  const { user } = useSession();
  const [params] = useSearchParams();
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [accountId, setAccountId] = useState(params.get("hesap") ?? "");
  const [amount, setAmount] = useState("");
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);
  const [pending, setPending] = useState(false);
  const [result, setResult] = useState<TransactionDetail | null>(null);
  const depositMode = mode === "deposit";

  function load() {
    setLoading(true);
    listAccounts()
      .then((next) => {
        const active = next.filter((account) => account.status === "Active");
        setAccounts(active);
        setAccountId((current) => current || active[0]?.id || "");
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
        <h1 className="font-display text-3xl">Para hareketi kapalı</h1>
        <p className="mt-2 text-sm text-ink-soft">Operasyon müşteri parasını yatırmaz, çekmez ve transfer etmez.</p>
        <Link to="/musteriler" className="mt-4 inline-block text-sm font-semibold text-brass">Müşteri yönetimine dön</Link>
      </Card>
    );
  }

  async function onSubmit(event: FormEvent) {
    event.preventDefault();
    const normalized = normalizeAmount(amount);
    if (!normalized || !accountId) {
      publishToast("err", "Tutar sıfırdan büyük olmalı ve en fazla iki kuruş basamağı taşımalıdır.");
      return;
    }
    setPending(true);
    setResult(null);
    try {
      const key = crypto.randomUUID();
      const response = depositMode
        ? await deposit(accountId, normalized, key)
        : await withdraw(accountId, normalized, key);
      setResult(response);
      const refreshed = (await listAccounts()).filter((account) => account.status === "Active");
      setAccounts(refreshed);
      publishToast("ok", `${response.referenceNumber} kaydedildi.`);
      setAmount("");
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
    <div className="grid gap-4 lg:grid-cols-[minmax(0,28rem)_1fr]">
      <div>
        <PageHeader
          title={depositMode ? "Para yatırma" : "Para çekme"}
          text={depositMode ? "Tutar hesaba alacak, kasaya borç yazılır." : "Tutar hesaptan borç, kasaya alacak yazılır."}
        />
        <Card>
          {accounts.length === 0 ? (
            <p className="text-sm">Aktif hesap yok. <Link className="font-semibold text-brass" to="/hesaplar">Hesap açın.</Link></p>
          ) : (
            <form onSubmit={(event) => void onSubmit(event)} className="space-y-4">
              <Field label="Hesap">
                <select className={controlClass} value={accountId} onChange={(event) => setAccountId(event.target.value)}>
                  {accounts.map((account) => (
                    <option key={account.id} value={account.id}>{account.name} · {account.accountNumber} · {formatMoney(account.balance)}</option>
                  ))}
                </select>
              </Field>
              <Field label="Tutar">
                <input className={controlClass} inputMode="decimal" placeholder="100,00" value={amount} onChange={(event) => setAmount(event.target.value)} required />
              </Field>
              <Button type="submit" disabled={pending}>{pending ? "İşleniyor…" : depositMode ? "Yatır" : "Çek"}</Button>
            </form>
          )}
        </Card>
      </div>
      <Card>
        <h2 className="font-semibold">Sonuç</h2>
        {result ? (
          <dl className="mt-3 space-y-2 text-sm">
            <div className="flex justify-between gap-3"><dt>Referans</dt><dd className="font-semibold">{result.referenceNumber}</dd></div>
            <div className="flex justify-between gap-3"><dt>Tutar</dt><dd>{formatMoney(result.amount)}</dd></div>
            <div className="flex justify-between gap-3"><dt>Durum</dt><dd>{result.status === "Succeeded" ? "Başarılı" : result.status}</dd></div>
            <div className="flex justify-between gap-3"><dt>Bacak</dt><dd>{result.entries.length}</dd></div>
          </dl>
        ) : (
          <p className="mt-3 text-sm text-ink-soft">Gönderdiğiniz işlem burada referans numarasıyla görünür. Her gönderim ayrı bir denemedir; aynı deneme iki kez yazılmaz.</p>
        )}
      </Card>
    </div>
  );
}
