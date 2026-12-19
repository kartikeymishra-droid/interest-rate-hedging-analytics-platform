import { useState } from 'react';
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  Tooltip,
  Legend,
  CartesianGrid,
} from 'recharts';
export type Cashflow = {
  leg: string;
  startDate: string;
  endDate: string;
  paymentDate: string;
  accrualFactor: number;
  rate: number;
  amount: number;
  discountFactor: number;
  presentValue: number;
};
const usd = (n: number) =>
  new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: 2,
  }).format(n);
export function CashflowTrace({ flows, direction }: { flows: Cashflow[]; direction: string }) {
  const [leg, setLeg] = useState('all'),
    [selected, setSelected] = useState(0);
  const visible = flows.filter((f) => leg === 'all' || f.leg === leg),
    flow = visible[Math.min(selected, visible.length - 1)];
  const fixed = flows.filter((f) => f.leg === 'fixed').reduce((s, f) => s + f.presentValue, 0),
    floating = flows.filter((f) => f.leg === 'floating').reduce((s, f) => s + f.presentValue, 0);
  function download() {
    const keys = [
      'leg',
      'startDate',
      'endDate',
      'paymentDate',
      'accrualFactor',
      'rate',
      'amount',
      'discountFactor',
      'presentValue',
    ] as const;
    const csv = [keys.join(','), ...flows.map((f) => keys.map((k) => f[k]).join(','))].join('\r\n');
    const url = URL.createObjectURL(new Blob([csv], { type: 'text/csv;charset=utf-8' }));
    const a = document.createElement('a');
    a.href = url;
    a.download = 'swap-cashflows.csv';
    a.click();
    setTimeout(() => URL.revokeObjectURL(url), 1000);
  }
  return (
    <section>
      <p className="eyebrow">FOLLOW THE MONEY</p>
      <h2>Every payment behind the price</h2>
      <p className="muted">
        These are the exact projected cash flows used by the C# swap pricer. Leg values below are
        unsigned. The selected contract direction determines which leg you receive.
      </p>
      <div className="chart">
        <ResponsiveContainer>
          <BarChart
            data={[
              { leg: 'Fixed leg', pv: fixed },
              { leg: 'Floating leg', pv: floating },
            ]}
          >
            <CartesianGrid stroke="var(--line)" />
            <XAxis dataKey="leg" />
            <YAxis />
            <Tooltip />
            <Legend />
            <Bar dataKey="pv" name="Present value (USD)" fill="var(--accent)" />
          </BarChart>
        </ResponsiveContainer>
      </div>
      <p className="formula">
        {direction === 'payFixed' ? 'Receive floating − pay fixed' : 'Receive fixed − pay floating'}{' '}
        = {usd(direction === 'payFixed' ? floating : fixed)} −{' '}
        {usd(direction === 'payFixed' ? fixed : floating)} ={' '}
        {usd(direction === 'payFixed' ? floating - fixed : fixed - floating)}
      </p>
      <div className="actions">
        <label>
          Payment leg
          <select
            value={leg}
            onChange={(e) => {
              setLeg(e.target.value);
              setSelected(0);
            }}
          >
            <option value="all">Both legs</option>
            <option value="fixed">Fixed payments</option>
            <option value="floating">Floating payments</option>
          </select>
        </label>
        <button onClick={download}>Download cash flows (CSV)</button>
      </div>
      {flow && (
        <div className="payment-inspector">
          <h3>
            Inspect payment {Math.min(selected + 1, visible.length)} / {visible.length}
          </h3>
          <label>
            Choose a payment
            <select
              value={Math.min(selected, visible.length - 1)}
              onChange={(e) => setSelected(Number(e.target.value))}
            >
              {visible.map((f, i) => (
                <option key={i} value={i}>
                  {f.leg} · {f.paymentDate}
                </option>
              ))}
            </select>
          </label>
          <div className="journey">
            <article>
              <small>01 / PROJECT</small>
              <h3>{(flow.rate * 100).toFixed(4)}% rate</h3>
              <p>
                {flow.leg === 'fixed'
                  ? 'The contract fixes this annual rate.'
                  : 'The forward rate comes from [DF(start) / DF(end) − 1] / accrual.'}
              </p>
            </article>
            <article>
              <small>02 / ACCRUE</small>
              <h3>{usd(flow.amount)}</h3>
              <p>
                Notional × rate × {flow.accrualFactor.toFixed(6)} year fraction. Accrual{' '}
                {flow.startDate} to {flow.endDate}.
              </p>
            </article>
            <article>
              <small>03 / DISCOUNT</small>
              <h3>{usd(flow.presentValue)}</h3>
              <p>
                Payment × {flow.discountFactor.toFixed(8)} discount factor. This is the contribution
                to its leg value today.
              </p>
            </article>
          </div>
        </div>
      )}
      <details>
        <summary>View all {visible.length} payments</summary>
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Leg</th>
                <th>Accrual start</th>
                <th>Payment date</th>
                <th>Year fraction</th>
                <th>Rate</th>
                <th>Payment</th>
                <th>Discount factor</th>
                <th>PV</th>
              </tr>
            </thead>
            <tbody>
              {visible.map((f, i) => (
                <tr key={i}>
                  <td>{f.leg}</td>
                  <td>{f.startDate}</td>
                  <td>{f.paymentDate}</td>
                  <td>{f.accrualFactor.toFixed(6)}</td>
                  <td>{(f.rate * 100).toFixed(4)}%</td>
                  <td>{usd(f.amount)}</td>
                  <td>{f.discountFactor.toFixed(8)}</td>
                  <td>{usd(f.presentValue)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </section>
  );
}
