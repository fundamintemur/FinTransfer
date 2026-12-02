import { useEffect, useState } from "react";
import { listAccounts, reportAccounts, reportPeriods, reportSummary } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, AccountMovement, PeriodBucket, ReportSummary } from "../api/types.ts";
import { FlowChart, type ChartPoint } from "../components/FlowChart.tsx";
import { Card, EmptyBlock, ErrorBlock, Kpi, PageHeader, Spinner, controlClass } from "../components/ui.tsx";
import { formatDay, formatMoney, formatMonth } from "../lib/format.ts";

type Granularity = "day" | "week" | "month";

export function ReportsPage() {
  const [accounts, setAccounts] = useState<Account[]>([]);
  const [accountId, setAccountId] = useState("");
  const [granularity, setGranularity] = useState<Granularity>("day");
  const [summary, setSummary] = useState<ReportSummary | null>(null);
  const [periods, setPeriods] = useState<PeriodBucket[]>([]);
  const [movements, setMovements] = useState<AccountMovement[]>([]);
  const [loading, setLoading] = useState(true);
  const [error, setError] = useState<string | null>(null);

  function load(nextAccount = accountId, nextGrain = granularity) {
    setLoading(true);
    setError(null);
    const id = nextAccount || undefined;
    Promise.all([reportSummary(id), reportPeriods(nextGrain, id), reportAccounts(id), listAccounts()])
      .then(([nextSummary, nextPeriods, nextMovements, nextAccounts]) => {
        setSummary(nextSummary);
        setPeriods(nextPeriods);
        setMovements(nextMovements);
        setAccounts(nextAccounts);
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
    // İlk yükleme.
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, []);

  const points: ChartPoint[] = periods.map((bucket) => ({
    label: granularity === "month" ? formatMonth(bucket.periodStart) : formatDay(bucket.periodStart),
    inflow: Number(bucket.totalInflow),
    outflow: Number(bucket.totalOutflow),
  }));

  return (
    <div>
      <PageHeader title="Raporlama" text="Giriş müşteri hesabındaki alacaktır. Çıkış borçtur. Kasa bu toplama girmez." />
      <div className="mb-4 flex flex-wrap gap-3">
        <select
          className={controlClass + " max-w-xs"}
          value={accountId}
          onChange={(event) => {
            setAccountId(event.target.value);
            load(event.target.value, granularity);
          }}
        >
          <option value="">Tüm görülebilen hesaplar</option>
          {accounts.map((account) => (
            <option key={account.id} value={account.id}>{account.accountNumber} · {account.name}</option>
          ))}
        </select>
        <div className="flex rounded-xl bg-card p-1 text-sm font-semibold">
          {(["day", "week", "month"] as const).map((value) => (
            <button
              key={value}
              type="button"
              className={`rounded-lg px-3 py-2 ${granularity === value ? "bg-ink text-paper" : ""}`}
              onClick={() => {
                setGranularity(value);
                load(accountId, value);
              }}
            >
              {value === "day" ? "Günlük" : value === "week" ? "Haftalık" : "Aylık"}
            </button>
          ))}
        </div>
      </div>
      {loading ? <Spinner label="Rapor hesaplanıyor" /> : null}
      {error ? <ErrorBlock message={error} onRetry={() => load()} /> : null}
      {!loading && !error && summary ? (
        <>
          <div className="grid gap-4 md:grid-cols-3">
            <Kpi label="Toplam giriş" value={formatMoney(summary.totalInflow)} />
            <Kpi label="Toplam çıkış" value={formatMoney(summary.totalOutflow)} />
            <Kpi label="Net akış" value={formatMoney(summary.netFlow)} />
          </div>
          <div className="mt-4 grid gap-4 md:grid-cols-2">
            <Kpi label="Başarılı işlem" value={String(summary.succeededCount)} hint={formatMoney(summary.succeededTotal)} />
            <Kpi label="Başarısız işlem" value={String(summary.failedCount)} hint={formatMoney(summary.failedTotal)} />
          </div>
          <Card className="mt-4">
            <h2 className="mb-3 font-semibold">Dönem grafiği</h2>
            <FlowChart points={points} empty="Bu aralıkta kova yok." />
          </Card>
          <Card className="mt-4">
            <h2 className="mb-3 font-semibold">Dönem tablosu</h2>
            {periods.length === 0 ? <EmptyBlock title="Kova yok" text="Seçilen hesaplarda bu dönemde hareket oluşmamış." /> : (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[36rem] text-left text-sm">
                  <thead className="text-xs text-ink-soft uppercase">
                    <tr>
                      <th className="py-2">Dönem</th>
                      <th className="py-2">Giriş</th>
                      <th className="py-2">Çıkış</th>
                      <th className="py-2">Başarılı</th>
                      <th className="py-2">Başarısız</th>
                    </tr>
                  </thead>
                  <tbody>
                    {periods.map((bucket) => (
                      <tr key={bucket.periodStart} className="border-t border-line">
                        <td className="py-2">{granularity === "month" ? formatMonth(bucket.periodStart) : formatDay(bucket.periodStart)}</td>
                        <td className="py-2">{formatMoney(bucket.totalInflow)}</td>
                        <td className="py-2">{formatMoney(bucket.totalOutflow)}</td>
                        <td className="py-2">{bucket.succeededCount}</td>
                        <td className="py-2">{bucket.failedCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
          <Card className="mt-4">
            <h2 className="mb-3 font-semibold">Hesap bazlı finansal hareket</h2>
            {movements.length === 0 ? <EmptyBlock title="Hesap yok" text="Görülebilen müşteri hesabı bulunamadı." /> : (
              <div className="overflow-x-auto">
                <table className="w-full min-w-[40rem] text-left text-sm">
                  <thead className="text-xs text-ink-soft uppercase">
                    <tr>
                      <th className="py-2">Hesap</th>
                      <th className="py-2">Giriş</th>
                      <th className="py-2">Çıkış</th>
                      <th className="py-2">Net</th>
                      <th className="py-2">Başarılı</th>
                      <th className="py-2">Başarısız</th>
                    </tr>
                  </thead>
                  <tbody>
                    {movements.map((row) => (
                      <tr key={row.accountId} className="border-t border-line">
                        <td className="py-2">{row.accountNumber}<span className="block text-xs text-ink-soft">{row.name}</span></td>
                        <td className="py-2">{formatMoney(row.totalInflow)}</td>
                        <td className="py-2">{formatMoney(row.totalOutflow)}</td>
                        <td className="py-2">{formatMoney(row.netFlow)}</td>
                        <td className="py-2">{row.succeededCount}</td>
                        <td className="py-2">{row.failedCount}</td>
                      </tr>
                    ))}
                  </tbody>
                </table>
              </div>
            )}
          </Card>
        </>
      ) : null}
    </div>
  );
}
