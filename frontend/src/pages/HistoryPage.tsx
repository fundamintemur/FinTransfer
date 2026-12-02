import { useEffect, useState, type FormEvent } from "react";
import { useSearchParams } from "react-router-dom";
import { getTransaction, listAccounts, listTransactions } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, HistoryQuery, Paged, TransactionDetail, TransactionItem } from "../api/types.ts";
import { Button, Card, EmptyBlock, ErrorBlock, Field, Modal, PageHeader, Spinner, StatusPill, controlClass } from "../components/ui.tsx";
import { formatMoney, formatWhen, isoExclusiveEnd, isoStart, labelType } from "../lib/format.ts";

const emptyPage: Paged<TransactionItem> = { items: [], page: 1, pageSize: 20, totalCount: 0, totalPages: 0 };

export function HistoryPage() {
  const [params] = useSearchParams();
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [accountId, setAccountId] = useState(params.get("hesap") ?? "");
  const [from, setFrom] = useState("");
  const [to, setTo] = useState("");
  const [type, setType] = useState("");
  const [status, setStatus] = useState("");
  const [minAmount, setMinAmount] = useState("");
  const [maxAmount, setMaxAmount] = useState("");
  const [sort, setSort] = useState<"createdAt" | "amount">("createdAt");
  const [direction, setDirection] = useState<"asc" | "desc">("desc");
  const [page, setPage] = useState(1);
  const [result, setResult] = useState<Paged<TransactionItem>>(emptyPage);
  const [detail, setDetail] = useState<TransactionDetail | null>(null);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  function query(nextPage: number): HistoryQuery {
    return {
      accountId: accountId || undefined,
      from: from ? isoStart(from) : undefined,
      to: to ? isoExclusiveEnd(to) : undefined,
      type: type || undefined,
      status: status || undefined,
      minAmount: minAmount || undefined,
      maxAmount: maxAmount || undefined,
      page: nextPage,
      pageSize: 20,
      sort,
      direction,
    };
  }

  function load(nextPage: number) {
    setLoading(true);
    setError(null);
    listTransactions(query(nextPage))
      .then((pageResult) => {
        setResult(pageResult);
        setPage(pageResult.page);
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    listAccounts().then(setAccounts).catch(() => setAccounts([]));
    load(1);
    // İlk açılış. Filtreler formdan uygulanır.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  function apply(event: FormEvent) {
    event.preventDefault();
    load(1);
  }

  async function openDetail(id: string) {
    try {
      setDetail(await getTransaction(id));
    } catch (caught) {
      setError(readProblem(caught));
    }
  }

  return (
    <div>
      <PageHeader title="İşlem geçmişi" text="Başlangıç günü dahildir, bitiş günü de dahildir. Sıralama tarih ya da tutara göredir." />
      <Card className="mb-4">
        <form onSubmit={apply} className="grid gap-3 md:grid-cols-4">
          <Field label="Hesap">
            <select className={controlClass} value={accountId} onChange={(event) => setAccountId(event.target.value)}>
              <option value="">Görülebilen hesaplar</option>
              {accounts.map((account) => (
                <option key={account.id} value={account.id}>{account.accountNumber}</option>
              ))}
            </select>
          </Field>
          <Field label="Başlangıç"><input className={controlClass} type="date" value={from} onChange={(event) => setFrom(event.target.value)} /></Field>
          <Field label="Bitiş"><input className={controlClass} type="date" value={to} onChange={(event) => setTo(event.target.value)} /></Field>
          <Field label="Tür">
            <select className={controlClass} value={type} onChange={(event) => setType(event.target.value)}>
              <option value="">Tümü</option>
              <option value="Deposit">Yatırma</option>
              <option value="Withdraw">Çekme</option>
              <option value="Transfer">Transfer</option>
            </select>
          </Field>
          <Field label="Durum">
            <select className={controlClass} value={status} onChange={(event) => setStatus(event.target.value)}>
              <option value="">Tümü</option>
              <option value="Succeeded">Başarılı</option>
              <option value="Failed">Başarısız</option>
              <option value="Pending">Bekliyor</option>
            </select>
          </Field>
          <Field label="Alt tutar"><input className={controlClass} value={minAmount} onChange={(event) => setMinAmount(event.target.value)} placeholder="0.00" /></Field>
          <Field label="Üst tutar"><input className={controlClass} value={maxAmount} onChange={(event) => setMaxAmount(event.target.value)} placeholder="1000.00" /></Field>
          <Field label="Sıra">
            <div className="grid grid-cols-2 gap-2">
              <select className={controlClass} value={sort} onChange={(event) => setSort(event.target.value as "createdAt" | "amount")}>
                <option value="createdAt">Tarih</option>
                <option value="amount">Tutar</option>
              </select>
              <select className={controlClass} value={direction} onChange={(event) => setDirection(event.target.value as "asc" | "desc")}>
                <option value="desc">Azalan</option>
                <option value="asc">Artan</option>
              </select>
            </div>
          </Field>
          <div className="md:col-span-4"><Button type="submit">Filtrele</Button></div>
        </form>
      </Card>
      {loading ? <Spinner label="Geçmiş okunuyor" /> : null}
      {error ? <ErrorBlock message={error} onRetry={() => load(page)} /> : null}
      {!loading && !error && result.items.length === 0 ? <EmptyBlock title="Kayıt yok" text="Filtreyi genişletin veya ilk işlemi yapın." /> : null}
      {!loading && result.items.length > 0 ? (
        <Card>
          <ul className="space-y-3 md:hidden">
            {result.items.map((item) => (
              <li key={item.id}>
                <button type="button" className="flex w-full items-start justify-between gap-3 text-left" onClick={() => void openDetail(item.id)}>
                  <span>
                    <span className="block font-medium">{labelType(item.type)} · {formatMoney(item.amount)}</span>
                    <span className="block text-xs text-ink-soft">{formatWhen(item.createdAt)}</span>
                    <span className="block text-xs text-ink-soft">{item.referenceNumber}</span>
                  </span>
                  <StatusPill value={item.status} />
                </button>
              </li>
            ))}
          </ul>
          <div className="hidden overflow-x-auto md:block">
            <table className="w-full min-w-[40rem] text-left text-sm">
              <thead className="text-xs tracking-wide text-ink-soft uppercase">
                <tr>
                  <th className="py-2 font-medium">Tarih</th>
                  <th className="py-2 font-medium">Referans</th>
                  <th className="py-2 font-medium">Tür</th>
                  <th className="py-2 font-medium">Tutar</th>
                  <th className="py-2 font-medium">Durum</th>
                </tr>
              </thead>
              <tbody>
                {result.items.map((item) => (
                  <tr key={item.id} className="cursor-pointer border-t border-line hover:bg-paper" onClick={() => void openDetail(item.id)}>
                    <td className="py-3">{formatWhen(item.createdAt)}</td>
                    <td className="py-3 font-medium">{item.referenceNumber}</td>
                    <td className="py-3">{labelType(item.type)}</td>
                    <td className="py-3">{formatMoney(item.amount)}</td>
                    <td className="py-3"><StatusPill value={item.status} /></td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <div className="mt-4 flex items-center justify-between text-sm">
            <p>{result.totalCount} kayıt · sayfa {result.page}/{Math.max(result.totalPages, 1)}</p>
            <div className="flex gap-2">
              <Button tone="ghost" disabled={page <= 1} onClick={() => load(page - 1)}>Önceki</Button>
              <Button tone="ghost" disabled={page >= result.totalPages} onClick={() => load(page + 1)}>Sonraki</Button>
            </div>
          </div>
        </Card>
      ) : null}
      {detail ? (
        <Modal title={detail.referenceNumber} onClose={() => setDetail(null)}>
          <dl className="space-y-2 text-sm">
            <div className="flex justify-between"><dt>Tür</dt><dd>{labelType(detail.type)}</dd></div>
            <div className="flex justify-between"><dt>Tutar</dt><dd>{formatMoney(detail.amount)}</dd></div>
            <div className="flex justify-between"><dt>Durum</dt><dd><StatusPill value={detail.status} /></dd></div>
            <div className="flex justify-between"><dt>Tarih</dt><dd>{formatWhen(detail.createdAt)}</dd></div>
            {detail.failureCode ? <div className="flex justify-between"><dt>Hata kodu</dt><dd>{detail.failureCode}</dd></div> : null}
          </dl>
          <h3 className="mt-4 font-semibold">Defter bacakları</h3>
          {detail.entries.length === 0 ? <p className="mt-2 text-sm text-ink-soft">Başarısız işlemde bacak yazılmaz.</p> : (
            <ul className="mt-2 space-y-2 text-sm">
              {detail.entries.map((entry) => (
                <li key={entry.id} className="flex justify-between rounded-xl bg-paper px-3 py-2">
                  <span>{entry.direction === "Debit" ? "Borç" : "Alacak"}</span>
                  <span>{formatMoney(entry.amount)}</span>
                </li>
              ))}
            </ul>
          )}
        </Modal>
      ) : null}
    </div>
  );
}
