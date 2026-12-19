export const SNAPSHOT = '10000000-0000-0000-0000-000000000001';
export const PORTFOLIO = '20000000-0000-0000-0000-000000000001';
export type Bucket = { tenorMonths: number; dv01: number };
export type Quote = {
  instrument: string;
  tenorMonths: number;
  rate: number;
  forwardStartMonths?: number;
};
export type Point = {
  date: string;
  tenorYears: number;
  zeroRate: number;
  forwardRate: number;
  discountFactor: number;
};
export type Curve = {
  snapshotId: string;
  name: string;
  valuationDate: string;
  revision: number;
  inputs: Quote[];
  points: Point[];
  pillars: {
    tenorMonths: number;
    date: string;
    quote: number;
    discountFactor: number;
    zeroRate: number;
  }[];
};
export type Trade = {
  id: string;
  name: string;
  type: string;
  notional: number;
  startDate: string;
  maturityDate: string;
  fixedRate: number;
  strike: number;
  direction: string;
  isCap: boolean;
  normalVolatility: number;
};
export type Risk = {
  npv: number;
  dv01: number;
  keyRates: Bucket[];
  trades: { id: string; name: string; npv: number }[];
};
export type Scenario = {
  baseNpv: number;
  shockedNpv: number;
  pnl: number;
  trades: { id: string; name: string; baseNpv: number; shockedNpv: number; pnl: number }[];
};
export type Hedge = {
  initialNorm: number;
  residualNorm: number;
  residualRisk: Bucket[];
  hedges: { tenorMonths: number; notional: number; direction: string; parRate: number }[];
};
export async function api<T>(
  path: string,
  method = 'GET',
  body?: unknown,
  signal?: AbortSignal
): Promise<T> {
  const response = await fetch('/api/v1/' + path, {
    method,
    signal,
    headers: { 'Content-Type': 'application/json' },
    body: body === undefined ? undefined : JSON.stringify(body),
  });
  if (!response.ok) {
    const problem = await response.json().catch(() => ({}));
    throw new Error(
      Object.values(problem.errors ?? {})
        .flat()
        .join(' ') ||
        problem.detail ||
        problem.title ||
        `Request failed (${response.status})`
    );
  }
  return response.status === 204 ? (undefined as T) : response.json();
}
export const money = (value: number, decimals = 0) =>
  new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: decimals,
  }).format(value);
export const compact = (value: number) =>
  new Intl.NumberFormat('en-US', { notation: 'compact', maximumFractionDigits: 1 }).format(value);
export const percent = (value: number) => (value * 100).toFixed(3) + '%';
export const tenor = (months: number) => (months % 12 === 0 ? `${months / 12}Y` : `${months}M`);
export const contract = (trade: Trade) =>
  trade.type === 'swap'
    ? trade.direction === 'payFixed'
      ? 'Pay fixed'
      : 'Receive fixed'
    : trade.isCap
      ? 'Cap'
      : 'Floor';
export function downloadCsv(name: string, headers: string[], rows: (string | number)[][]) {
  const escape = (value: string | number) => {
    const text = String(value);
    const safe = typeof value === 'string' && /^[=+@\-\t\r]/.test(text) ? "'" + text : text;
    return '"' + safe.replaceAll('"', '""') + '"';
  };
  const csv = [headers, ...rows].map((row) => row.map(escape).join(',')).join('\r\n');
  const url = URL.createObjectURL(new Blob(['\ufeff' + csv], { type: 'text/csv;charset=utf-8' }));
  const a = document.createElement('a');
  a.href = url;
  a.download = name;
  a.click();
  setTimeout(() => URL.revokeObjectURL(url), 1000);
}
