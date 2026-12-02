import { Area, AreaChart, CartesianGrid, ResponsiveContainer, Tooltip, XAxis, YAxis } from "recharts";
import { formatMoney } from "../lib/format.ts";

export type ChartPoint = { label: string; inflow: number; outflow: number };

export function FlowChart({ points, empty }: { points: ChartPoint[]; empty: string }) {
  if (points.length === 0) {
    return <p className="py-10 text-center text-sm text-ink-soft">{empty}</p>;
  }

  return (
    <div className="h-64 w-full">
      <ResponsiveContainer width="100%" height="100%">
        <AreaChart data={points} margin={{ top: 8, right: 8, left: 0, bottom: 0 }}>
          <CartesianGrid stroke="#e4d9c8" vertical={false} />
          <XAxis dataKey="label" tick={{ fill: "#3d5146", fontSize: 12 }} axisLine={false} tickLine={false} />
          <YAxis tick={{ fill: "#3d5146", fontSize: 12 }} axisLine={false} tickLine={false} width={48} />
          <Tooltip formatter={(value) => formatMoney(Number(value ?? 0).toFixed(2))} />
          <Area type="monotone" dataKey="inflow" name="Giriş" stroke="#1f6b45" fill="#1f6b45" fillOpacity={0.16} />
          <Area type="monotone" dataKey="outflow" name="Çıkış" stroke="#a56b2b" fill="#a56b2b" fillOpacity={0.16} />
        </AreaChart>
      </ResponsiveContainer>
    </div>
  );
}
