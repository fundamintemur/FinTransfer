export function cents(value: string): number {
  const trimmed = value.trim();
  const negative = trimmed.startsWith("-");
  const [wholeRaw, fracRaw = ""] = trimmed.replace("-", "").split(".");
  const whole = Number(wholeRaw || "0");
  const frac = Number((fracRaw + "00").slice(0, 2));
  const total = whole * 100 + frac;
  return negative ? -total : total;
}

export function formatCents(total: number): string {
  const sign = total < 0 ? "-" : "";
  const abs = Math.abs(total);
  const lira = Math.trunc(abs / 100);
  const kurus = String(abs % 100).padStart(2, "0");
  return `${sign}${new Intl.NumberFormat("tr-TR").format(lira)},${kurus} TL`;
}

export function formatMoney(value: string): string {
  return formatCents(cents(value));
}

export function sumMoney(values: string[]): string {
  const total = values.reduce((sum, value) => sum + cents(value), 0);
  const sign = total < 0 ? "-" : "";
  const abs = Math.abs(total);
  return `${sign}${Math.trunc(abs / 100)}.${String(abs % 100).padStart(2, "0")}`;
}

export function formatWhen(iso: string): string {
  return new Intl.DateTimeFormat("tr-TR", {
    dateStyle: "medium",
    timeStyle: "short",
  }).format(new Date(iso));
}

export function formatDay(iso: string): string {
  return new Intl.DateTimeFormat("tr-TR", { day: "numeric", month: "short" }).format(new Date(iso));
}

export function formatMonth(iso: string): string {
  return new Intl.DateTimeFormat("tr-TR", { month: "long", year: "numeric" }).format(new Date(iso));
}

export function normalizeAmount(raw: string): string | null {
  const trimmed = raw.trim().replace(",", ".");
  if (!/^\d+(\.\d{1,2})?$/.test(trimmed)) {
    return null;
  }
  const [whole, frac = ""] = trimmed.split(".");
  if (whole === undefined || Number(trimmed) <= 0) {
    return null;
  }
  return `${whole}.${frac.padEnd(2, "0")}`;
}

export function isoStart(date: string): string {
  return new Date(`${date}T00:00:00Z`).toISOString();
}

export function isoExclusiveEnd(date: string): string {
  const day = new Date(`${date}T00:00:00Z`);
  day.setUTCDate(day.getUTCDate() + 1);
  return day.toISOString();
}

export function daysAgoIso(days: number): string {
  const day = new Date();
  day.setUTCDate(day.getUTCDate() - days);
  day.setUTCHours(0, 0, 0, 0);
  return day.toISOString();
}

const typeLabels: Record<string, string> = {
  Deposit: "Yatırma",
  Withdraw: "Çekme",
  Transfer: "Transfer",
};

const statusLabels: Record<string, string> = {
  Succeeded: "Başarılı",
  Failed: "Başarısız",
  Pending: "Bekliyor",
  Active: "Aktif",
  Passive: "Pasif",
};

const roleLabels: Record<string, string> = {
  Customer: "Müşteri",
  BackOffice: "Operasyon",
};

export function labelType(value: string) {
  return typeLabels[value] ?? value;
}

export function labelStatus(value: string) {
  return statusLabels[value] ?? value;
}

export function labelRole(value: string) {
  return roleLabels[value] ?? value;
}

export function fullName(firstName: string, lastName: string) {
  return `${firstName} ${lastName}`;
}
