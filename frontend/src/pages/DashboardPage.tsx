import { useEffect, useState } from "react";
import { Link } from "react-router-dom";
import { listAccounts, listTransactions, reportPeriods, reportSummary } from "../api/endpoints.ts";
import { readProblem } from "../api/problem.ts";
import type { Account, PeriodBucket, ReportSummary, TransactionItem } from "../api/types.ts";
import { useSession } from "../auth/session.tsx";
import { FlowChart, type ChartPoint } from "../components/FlowChart.tsx";
import { Card, EmptyBlock, ErrorBlock, Kpi, PageHeader, Spinner, StatusPill } from "../components/ui.tsx";
import { daysAgoIso, formatDay, formatMoney, formatMonth, formatWhen, labelType, sumMoney } from "../lib/format.ts";

type DashboardData = {
  accounts: Account[];
  summary: ReportSummary;
  recent: TransactionItem[];
  daily: PeriodBucket[];
  monthly: PeriodBucket[];
};

export function DashboardPage() {
  const { user } = useSession();
  const [data, setData] = useState<DashboardData | null>(null);
  const [error, setError] = useState<string | null>(null);
  const [loading, setLoading] = useState(true);

  function load() {
    setLoading(true);
    setError(null);
    const tomorrow = new Date();
    tomorrow.setUTCDate(tomorrow.getUTCDate() + 1);
    const to = tomorrow.toISOString();
    Promise.all([
      listAccounts(),
      reportSummary(),
      listTransactions({ page: 1, pageSize: 5, sort: "createdAt", direction: "desc" }),
      reportPeriods("day", undefined, daysAgoIso(30), to),
      reportPeriods("month", undefined, daysAgoIso(180), to),
    ])
      .then(([accounts, summary, recent, daily, monthly]) => {
        setData({ accounts, summary, recent: recent.items, daily, monthly });
      })
      .catch((caught: unknown) => setError(readProblem(caught)))
      .finally(() => setLoading(false));
  }

  useEffect(() => {
    load();
  }, []);

  if (loading) {
    return <Spinner label="Panel hazırlanıyor" />;
  }

  if (error || !data || !user) {
    return <ErrorBlock message={error ?? "Panel açılamadı."} onRetry={load} />;
  }

  const balance = sumMoney(data.accounts.map((account) => account.balance));

  return (
    <div>
      <PageHeader
        title={`İyi günler, ${user.firstName}`}
        text={user.role === "BackOffice" ? "Operasyon görünümü. Müşteri kasaları ve hareket özeti." : "Hesaplarınızın bakiyesi ve son hareketler."}
      />
      <div className="grid gap-4 md:grid-cols-3">
        <Kpi label="Toplam bakiye" value={formatMoney(balance)} hint={`${data.accounts.length} hesap`} />
        <Kpi label="Toplam para girişi" value={formatMoney(data.summary.totalInflow)} hint={`${data.summary.succeededCount} başarılı işlem`} />
        <Kpi label="Toplam para çıkışı" value={formatMoney(data.summary.totalOutflow)} hint={`Net ${formatMoney(data.summary.netFlow)}`} />
      </div>
      <div className="mt-4 grid gap-4 lg:grid-cols-2">
        <Card>
          <h2 className="mb-3 font-semibold">Günlük hareket</h2>
          <FlowChart points={toPoints(data.daily, "day")} empty="Son 30 günde grafik için hareket yok." />
        </Card>
        <Card>
          <h2 className="mb-3 font-semibold">Aylık hareket</h2>
          <FlowChart points={toPoints(data.monthly, "month")} empty="Son aylarda grafik için hareket yok." />
        </Card>
      </div>
      <Card className="mt-4">
        <div className="mb-3 flex items-center justify-between">
          <h2 className="font-semibold">Son işlemler</h2>
          <Link to="/gecmis" className="text-sm font-semibold text-brass">Tüm geçmiş</Link>
        </div>
        {data.recent.length === 0 ? (
          <EmptyBlock title="Henüz işlem yok" text={user.role === "BackOffice" ? "Müşteri hareketi oluşunca burada görünür." : "İlk yatırmayı Hesaplarım üzerinden başlatabilirsiniz."} />
        ) : (
          <TransactionTable items={data.recent} />
        )}
      </Card>
    </div>
  );
}

function toPoints(buckets: PeriodBucket[], kind: "day" | "month"): ChartPoint[] {
  return buckets.map((bucket) => ({
    label: kind === "day" ? formatDay(bucket.periodStart) : formatMonth(bucket.periodStart),
    inflow: Number(bucket.totalInflow),
    outflow: Number(bucket.totalOutflow),
  }));
}

function TransactionTable({ items }: { items: TransactionItem[] }) {
  return (
    <>
      <ul className="space-y-3 md:hidden">
        {items.map((item) => (
          <li key={item.id} className="flex items-start justify-between gap-3 border-b border-line pb-3 text-sm">
            <div>
              <p className="font-medium">{labelType(item.type)}</p>
              <p className="text-ink-soft">{formatWhen(item.createdAt)}</p>
              <p className="text-xs text-ink-soft">{item.referenceNumber}</p>
            </div>
            <div className="text-right">
              <p className="font-semibold">{formatMoney(item.amount)}</p>
              <StatusPill value={item.status} />
            </div>
          </li>
        ))}
      </ul>
      <div className="hidden overflow-x-auto md:block">
      <table className="w-full min-w-[36rem] text-left text-sm">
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
          {items.map((item) => (
            <tr key={item.id} className="border-t border-line">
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
    </>
  );
}
