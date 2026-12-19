import { useState } from 'react';
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  XAxis,
  YAxis,
  Tooltip,
  CartesianGrid,
  ReferenceLine,
} from 'recharts';
import { money, percent, tenor, downloadCsv, type Bucket } from './model';
import { PanelHeading } from './ui';
export type Optionlet = {
  startDate: string;
  endDate: string;
  paymentDate: string;
  accrualFactor: number;
  expiryYears: number;
  forwardRate: number;
  strike: number;
  normalVolatility: number;
  discountFactor: number;
  price: number;
  vega: number;
};
export function OptionletTrace({ optionlets, isCap }: { optionlets: Optionlet[]; isCap: boolean }) {
  const [index, setIndex] = useState(0);
  const item = optionlets[Math.min(index, optionlets.length - 1)];
  if (!item) return null;
  const total = optionlets.reduce((s, p) => s + p.price, 0);
  return (
    <section>
      <PanelHeading
        eyebrow="FOLLOW THE OPTIONLETS"
        title={`Inside the ${isCap ? 'cap' : 'floor'} premium`}
        description="The domain prices each quarterly accrual as a normal-model option. Add their discounted premiums to recover the total."
        action={
          <button
            onClick={() =>
              downloadCsv(
                'optionlet-trace.csv',
                [
                  'Accrual start',
                  'Accrual end',
                  'Payment',
                  'Accrual fraction',
                  'Expiry years',
                  'Forward',
                  'Strike',
                  'Normal vol',
                  'Discount factor',
                  'Premium USD',
                  'Vega USD per vol bp',
                ],
                optionlets.map((p) => [
                  p.startDate,
                  p.endDate,
                  p.paymentDate,
                  p.accrualFactor,
                  p.expiryYears,
                  p.forwardRate,
                  p.strike,
                  p.normalVolatility,
                  p.discountFactor,
                  p.price,
                  p.vega,
                ])
              )
            }
          >
            Export optionlets
          </button>
        }
      />
      <p className="formula">
        {optionlets.length} optionlet premiums sum to {money(total, 2)}
      </p>
      <div className="chart">
        <ResponsiveContainer>
          <BarChart data={optionlets}>
            <CartesianGrid stroke="var(--line)" vertical={false} />
            <XAxis dataKey="paymentDate" minTickGap={50} />
            <YAxis />
            <Tooltip />
            <Bar name="Optionlet premium (USD)" dataKey="price" fill="var(--accent)" />
          </BarChart>
        </ResponsiveContainer>
      </div>
      <div className="payment-inspector">
        <label>
          Inspect a quarterly optionlet
          <select
            value={Math.min(index, optionlets.length - 1)}
            onChange={(e) => setIndex(Number(e.target.value))}
          >
            {optionlets.map((p, i) => (
              <option key={i} value={i}>
                {i + 1} / payment {p.paymentDate}
              </option>
            ))}
          </select>
        </label>
        <div className="journey">
          <article>
            <small>01 / PROJECT THE RATE</small>
            <h3>{percent(item.forwardRate)} forward</h3>
            <p>
              Accrual {item.startDate} to {item.endDate}. The curve implies this rate. Contract
              strike: {percent(item.strike)}.
            </p>
          </article>
          <article>
            <small>02 / VALUE THE OPTION</small>
            <h3>{(item.normalVolatility * 10000).toFixed(1)} vol bp</h3>
            <p>
              Normal-model uncertainty over {item.expiryYears.toFixed(3)} years to accrual start.
              The accrual fraction is {item.accrualFactor.toFixed(6)}.
            </p>
          </article>
          <article>
            <small>03 / DISCOUNT & AGGREGATE</small>
            <h3>{money(item.price, 2)} premium</h3>
            <p>
              Discount factor: {item.discountFactor.toFixed(8)}. Vega: {money(item.vega, 2)} per one
              normal-volatility bp.
            </p>
          </article>
        </div>
      </div>
      <details>
        <summary>Show every optionlet</summary>
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Payment</th>
                <th>Forward</th>
                <th>Strike</th>
                <th>Expiry (years)</th>
                <th>Discount</th>
                <th className="numeric">Premium</th>
                <th className="numeric">Vega / vol bp</th>
              </tr>
            </thead>
            <tbody>
              {optionlets.map((p, i) => (
                <tr key={i}>
                  <td>{p.paymentDate}</td>
                  <td>{percent(p.forwardRate)}</td>
                  <td>{percent(p.strike)}</td>
                  <td>{p.expiryYears.toFixed(3)}</td>
                  <td>{p.discountFactor.toFixed(6)}</td>
                  <td className="numeric">{money(p.price, 2)}</td>
                  <td className="numeric">{money(p.vega, 2)}</td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
      </details>
    </section>
  );
}
export function TradeRiskTrace({ buckets }: { buckets: Bucket[] }) {
  return (
    <section>
      <PanelHeading
        eyebrow="SINGLE-TRADE RISK"
        title="Which market quotes move this price?"
        description="Bump one quote down and up by one basis point, rebuild the curve, and reprice the same contract."
      />
      <div className="chart">
        <ResponsiveContainer>
          <BarChart data={buckets.map((b) => ({ ...b, tenor: tenor(b.tenorMonths) }))}>
            <CartesianGrid stroke="var(--line)" vertical={false} />
            <XAxis dataKey="tenor" />
            <YAxis />
            <ReferenceLine y={0} stroke="var(--muted)" />
            <Tooltip />
            <Bar name="Key-rate DV01 (USD/bp)" dataKey="dv01" fill="var(--blue)" />
          </BarChart>
        </ResponsiveContainer>
      </div>
      <details>
        <summary>Inspect exact bucket sensitivities</summary>
        <table>
          <thead>
            <tr>
              <th>Pillar</th>
              <th className="numeric">DV01 (USD/bp)</th>
            </tr>
          </thead>
          <tbody>
            {buckets.map((b) => (
              <tr key={b.tenorMonths}>
                <td>{tenor(b.tenorMonths)}</td>
                <td className="numeric">{money(b.dv01, 2)}</td>
              </tr>
            ))}
          </tbody>
        </table>
      </details>
    </section>
  );
}
