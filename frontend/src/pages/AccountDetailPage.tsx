import { useEffect, useState } from "react";
import { Link, useParams } from "react-router-dom";
import { getAccount, listTransactions } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, TransactionItem } from "../api/types.ts";
import { useSession } from "../auth/session.tsx";
import { Card, ErrorBlock, PageHeader, Spinner, StatusPill } from "../components/ui.tsx";
import { formatMoney, formatWhen, labelType } from "../lib/format.ts";

export function AccountDetailPage() {
  const { accountId = "" } = useParams();
  const { user } = useSession();
  const [account, setAccount] = useState<Account | null>(null);
  const [items, setItems] = useState<TransactionItem[]>([]);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);
  const office = user?.role === "BackOffice";

  function load() {
    setLoading(true);
    setError(null);
    Promise.all([
      getAccount(accountId),
      listTransactions({ accountId, page: 1, pageSize: 8, sort: "createdAt", direction: "desc" }),
    ])
      .then(([nextAccount, history]) => {
        setAccount(nextAccount);
        setItems(history.items);
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
  }, [accountId]);

  if (loading) {
    return <Spinner label="Hesap okunuyor" />;
  }

  if (error || !account) {
    return <ErrorBlock message={error ?? "Hesap bulunamadı."} onRetry={load} />;
  }

  return (
    <div>
      <PageHeader title={account.name} text={`${account.accountNumber} · ${account.currency}`} action={<StatusPill value={account.status} />} />
      <Card>
        <p className="text-xs font-semibold tracking-wide text-ink-soft uppercase">Bakiye</p>
        <p className="mt-2 font-display text-5xl">{formatMoney(account.balance)}</p>
        {!office ? (
          <div className="mt-5 flex flex-wrap gap-2">
            <Link className="rounded-xl bg-ink px-4 py-2.5 text-sm font-semibold text-paper" to={`/yatirma?hesap=${account.id}`}>Para yatır</Link>
            <Link className="rounded-xl border border-line bg-white px-4 py-2.5 text-sm font-semibold" to={`/cekme?hesap=${account.id}`}>Para çek</Link>
            <Link className="rounded-xl border border-line bg-white px-4 py-2.5 text-sm font-semibold" to={`/transfer?hesap=${account.id}`}>Transfer</Link>
          </div>
        ) : (
          <p className="mt-4 text-sm text-ink-soft">Operasyon bakiyeyi görür, parayı hareket ettirmez.</p>
        )}
      </Card>
      <Card className="mt-4">
        <h2 className="mb-3 font-semibold">Son hareketler</h2>
        {items.length === 0 ? <p className="text-sm text-ink-soft">Bu hesapta henüz işlem yok.</p> : (
          <ul className="divide-y divide-line">
            {items.map((item) => (
              <li key={item.id} className="flex items-center justify-between gap-3 py-3 text-sm">
                <div>
                  <p className="font-medium">{labelType(item.type)} · {item.referenceNumber}</p>
                  <p className="text-ink-soft">{formatWhen(item.createdAt)}</p>
                </div>
                <div className="text-right">
                  <p className="font-semibold">{formatMoney(item.amount)}</p>
                  <StatusPill value={item.status} />
                </div>
              </li>
            ))}
          </ul>
        )}
        <Link to={`/gecmis?hesap=${account.id}`} className="mt-3 inline-block text-sm font-semibold text-brass">Tüm geçmiş</Link>
      </Card>
    </div>
  );
}
