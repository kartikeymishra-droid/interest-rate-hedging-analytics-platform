import { useState } from 'react';
import {
  ResponsiveContainer,
  LineChart,
  Line,
  XAxis,
  YAxis,
  Tooltip,
  Legend,
  CartesianGrid,
} from 'recharts';
const usd = (n: number) =>
  new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: 0,
  }).format(n);
type Point = { shock: number; actual: number; estimate: number; difference: number };
export function StressLab({
  snapshotId,
  portfolioId,
  interpolation,
  dv01,
}: {
  snapshotId: string;
  portfolioId: string;
  interpolation: string;
  dv01: number;
}) {
  const [range, setRange] = useState(100),
    [points, setPoints] = useState<Point[]>([]),
    [busy, setBusy] = useState(false),
    [error, setError] = useState('');
  async function run() {
    setBusy(true);
    setError('');
    setPoints([]);
    try {
      const rows: Point[] = [];
      for (const multiplier of [-1, -0.5, -0.25, 0, 0.25, 0.5, 1]) {
        const shock = range * multiplier;
        const response = await fetch(`/api/v1/portfolios/${portfolioId}/scenario`, {
          method: 'POST',
          headers: { 'Content-Type': 'application/json' },
          body: JSON.stringify({
            snapshotId,
            interpolation,
            kind: 'parallel',
            magnitudeBasisPoints: shock,
          }),
        });
        if (!response.ok) {
          const problem = await response.json().catch(() => ({}));
          throw new Error(problem.detail || problem.title || 'Stress calculation failed.');
        }
        const result = (await response.json()) as { pnl: number };
        const estimate = -dv01 * shock;
        rows.push({ shock, actual: result.pnl, estimate, difference: result.pnl - estimate });
      }
      setPoints(rows);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <section>
      <p className="eyebrow">EXPERIMENT 02 / TEST THE APPROXIMATION</p>
      <h2>When does DV01 stop telling the whole story?</h2>
      <p>
        DV01 measures a small move around today's curve. A larger shock can expose curvature and
        option effects. Compare the straight-line estimate with full portfolio repricing.
      </p>
      <div className="actions">
        <label>
          Parallel shock range
          <select
            disabled={busy}
            value={range}
            onChange={(e) => {
              setRange(Number(e.target.value));
              setPoints([]);
            }}
          >
            <option value={25}>−25 to +25 bp</option>
            <option value={100}>−100 to +100 bp</option>
            <option value={200}>−200 to +200 bp</option>
          </select>
        </label>
        <button className="primary" disabled={busy} onClick={() => void run()}>
          {busy ? 'Repricing seven scenarios...' : 'Compare actual vs DV01'}
        </button>
      </div>
      <p className="formula">Estimated P&amp;L = (−DV01) × shock. Current DV01: {usd(dv01)} / bp</p>
      {error && (
        <p role="alert" className="error">
          {error}
        </p>
      )}
      {points.length > 0 && (
        <>
          <div className="chart">
            <ResponsiveContainer>
              <LineChart data={points}>
                <CartesianGrid stroke="var(--line)" />
                <XAxis dataKey="shock" type="number" unit=" bp" />
                <YAxis />
                <Tooltip />
                <Legend />
                <Line dataKey="actual" name="Full repricing (USD)" stroke="var(--accent)" />
                <Line
                  dataKey="estimate"
                  name="DV01 estimate (USD)"
                  stroke="var(--blue)"
                  strokeDasharray="5 5"
                />
              </LineChart>
            </ResponsiveContainer>
          </div>
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Shock</th>
                  <th>Repriced P&amp;L</th>
                  <th>DV01 estimate</th>
                  <th>Difference</th>
                </tr>
              </thead>
              <tbody>
                {points.map((p) => (
                  <tr key={p.shock}>
                    <td>
                      {p.shock > 0 ? '+' : ''}
                      {p.shock} bp
                    </td>
                    <td>{usd(p.actual)}</td>
                    <td>{usd(p.estimate)}</td>
                    <td>{usd(p.difference)}</td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <p className="explain">
            The gap reflects effects beyond first-order DV01, including option curvature, nonlinear
            recalibration, and the finite bump used to compute DV01. Trade terms and normal
            volatility remain fixed throughout.
          </p>
        </>
      )}
    </section>
  );
}
