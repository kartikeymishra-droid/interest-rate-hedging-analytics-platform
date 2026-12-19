import { useEffect, useState } from 'react';
import type { Trade } from './model';
import { SourceCode } from './Glossary';
import { OptionletTrace, TradeRiskTrace, type Optionlet } from './OptionletTrace';
import {
  ResponsiveContainer,
  LineChart,
  Line,
  XAxis,
  YAxis,
  Tooltip,
  CartesianGrid,
  Legend,
} from 'recharts';
import sources from './sources.json';
import { CashflowTrace, type Cashflow } from './CashflowTrace';
type Result = {
  optionlets?: Optionlet[];
  cashflows?: Cashflow[];
  npv?: number;
  price?: number;
  parRate?: number;
  fixedLegPv?: number;
  floatingLegPv?: number;
  dv01: number;
  vega?: number;
  keyRates: { tenorMonths: number; dv01: number }[];
};
const usd = (v: number) =>
  new Intl.NumberFormat('en-US', {
    style: 'currency',
    currency: 'USD',
    maximumFractionDigits: 2,
  }).format(v);
const initial = {
  instrument: 'swap',
  notional: 1000000,
  rate: 4,
  volatility: 100,
  startDate: '2025-04-02',
  maturityDate: '2030-01-02',
  direction: 'payFixed',
  isCap: true,
};
export function PricingLab({
  snapshotId,
  interpolation,
  initialTrade,
}: {
  snapshotId: string;
  interpolation: string;
  initialTrade?: Trade;
}) {
  const [terms, setTerms] = useState(() => {
      try {
        const saved = JSON.parse(
          sessionStorage.getItem('sofr-lab-' + (initialTrade?.id ?? 'scratch')) ?? 'null'
        );
        if (
          saved &&
          typeof saved.rate === 'number' &&
          typeof saved.notional === 'number' &&
          typeof saved.startDate === 'string' &&
          typeof saved.maturityDate === 'string' &&
          ['swap', 'capfloor'].includes(saved.instrument)
        )
          return saved as typeof initial;
      } catch {}
      return initialTrade
        ? {
            instrument: initialTrade.type === 'swap' ? 'swap' : 'capfloor',
            notional: initialTrade.notional,
            rate:
              (initialTrade.type === 'swap' ? initialTrade.fixedRate : initialTrade.strike) * 100,
            volatility: initialTrade.normalVolatility * 10000,
            startDate: initialTrade.startDate,
            maturityDate: initialTrade.maturityDate,
            direction: initialTrade.direction,
            isCap: initialTrade.isCap,
          }
        : initial;
    }),
    [result, setResult] = useState<Result>(),
    [baseline, setBaseline] = useState<Result>(),
    [sweep, setSweep] = useState<{ rate: number; value: number }[]>([]),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(''),
    [request, setRequest] = useState<unknown>(),
    [axis, setAxis] = useState('rate'),
    [pinnedTerms, setPinnedTerms] = useState<typeof initial>();
  useEffect(() => {
    try {
      sessionStorage.setItem('sofr-lab-' + (initialTrade?.id ?? 'scratch'), JSON.stringify(terms));
    } catch {}
  }, [terms, initialTrade?.id]);
  function update(p: Partial<typeof initial>) {
    setTerms({ ...terms, ...p });
    setResult(undefined);
    setSweep([]);
    setError('');
    setRequest(undefined);
  }
  async function price(rate = terms.rate, vol = terms.volatility) {
    const trade = {
      notional: terms.notional,
      startDate: terms.startDate,
      maturityDate: terms.maturityDate,
      ...(terms.instrument === 'swap'
        ? { fixedRate: rate / 100, direction: terms.direction }
        : { strike: rate / 100, isCap: terms.isCap }),
    };
    const body = {
      snapshotId,
      interpolation,
      trade,
      ...(terms.instrument === 'swap' ? {} : { normalVolatility: vol / 10000 }),
    };
    const r = await fetch(`/api/v1/pricing/${terms.instrument}`, {
      method: 'POST',
      headers: { 'Content-Type': 'application/json' },
      body: JSON.stringify(body),
    });
    if (!r.ok) {
      const e = await r.json().catch(() => ({}));
      throw new Error(
        Object.values(e.errors ?? {})
          .flat()
          .join(' ') ||
          e.detail ||
          e.title ||
          'Pricing failed'
      );
    }
    return { body, value: (await r.json()) as Result };
  }
  async function calculate(withSweep = false) {
    setBusy(true);
    setError('');
    setResult(undefined);
    setSweep([]);
    try {
      const current = await price();
      setRequest(current.body);
      setResult(current.value);
      if (withSweep) {
        const points = [];
        for (const delta of [-100, -50, -25, 0, 25, 50, 100]) {
          const rate = axis === 'rate' ? terms.rate + delta / 100 : terms.rate;
          const vol =
            axis === 'volatility' ? Math.max(0, terms.volatility + delta) : terms.volatility;
          const p = delta === 0 ? current : await price(rate, vol);
          points.push({
            rate: axis === 'rate' ? rate : vol,
            value: p.value.npv ?? p.value.price ?? 0,
          });
        }
        setSweep(points.filter((p, i, a) => a.findIndex((x) => x.rate === p.rate) === i));
      }
    } catch (e) {
      setResult(undefined);
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <section className="lab-intro">
        <p className="eyebrow">EXPERIMENT 01 / VALUE A SINGLE TRADE</p>
        <h2>Change a number. See the mechanics.</h2>
        <p>
          Choose a swap, cap, or floor and price it on the current SOFR curve. These experiments do
          not save trades. Pin a result, change an input, and compare the difference.
        </p>
        <div className="chips">
          <span>1 basis point = 0.01%</span>
          <span>Notional = reference amount</span>
          <span>NPV = value today</span>
        </div>
      </section>
      <div className="lab-grid">
        <section>
          <h2>Your experiment</h2>
          {initialTrade && <p className="badge">Based on: {initialTrade.name}</p>}
          <fieldset disabled={busy}>
            <div className="fields">
              <label>
                Contract
                <select
                  value={terms.instrument === 'swap' ? 'swap' : terms.isCap ? 'cap' : 'floor'}
                  onChange={(e) => {
                    setBaseline(undefined);
                    setAxis('rate');
                    update({
                      instrument: e.target.value === 'swap' ? 'swap' : 'capfloor',
                      isCap: e.target.value !== 'floor',
                    });
                  }}
                >
                  <option value="swap">Interest rate swap</option>
                  <option value="cap">Purchased cap</option>
                  <option value="floor">Purchased floor</option>
                </select>
              </label>
              <label>
                Notional (USD)
                <input
                  type="number"
                  min="1"
                  value={terms.notional}
                  onChange={(e) => update({ notional: Number(e.target.value) })}
                />
              </label>
              <label>
                {terms.instrument === 'swap' ? 'Fixed rate' : 'Strike'} (%)
                <input
                  type="number"
                  step="0.05"
                  value={terms.rate}
                  onChange={(e) => update({ rate: Number(e.target.value) })}
                />
              </label>
              <label>
                Start date
                <input
                  type="date"
                  value={terms.startDate}
                  onChange={(e) => update({ startDate: e.target.value })}
                />
              </label>
              <label>
                Maturity date
                <input
                  type="date"
                  value={terms.maturityDate}
                  onChange={(e) => update({ maturityDate: e.target.value })}
                />
              </label>
              {terms.instrument === 'swap' ? (
                <label>
                  Cash flow direction
                  <select
                    value={terms.direction}
                    onChange={(e) => update({ direction: e.target.value })}
                  >
                    <option value="payFixed">Pay fixed / receive floating</option>
                    <option value="receiveFixed">Receive fixed / pay floating</option>
                  </select>
                </label>
              ) : (
                <label>
                  Normal volatility (bp)
                  <input
                    type="number"
                    min="0"
                    step="5"
                    value={terms.volatility}
                    onChange={(e) => update({ volatility: Number(e.target.value) })}
                  />
                </label>
              )}
            </div>
            <label className="slider-label">
              Explore {terms.instrument === 'swap' ? 'fixed rate' : 'strike'}:{' '}
              {terms.rate.toFixed(2)}%
              <input
                type="range"
                min="0"
                max="8"
                step="0.05"
                value={terms.rate}
                onChange={(e) => update({ rate: Number(e.target.value) })}
              />
            </label>
            <div className="actions">
              <button className="primary" onClick={() => void calculate()}>
                Price experiment
              </button>
              <button
                onClick={() => {
                  update(
                    initialTrade
                      ? {
                          instrument: initialTrade.type === 'swap' ? 'swap' : 'capfloor',
                          notional: initialTrade.notional,
                          rate:
                            (initialTrade.type === 'swap'
                              ? initialTrade.fixedRate
                              : initialTrade.strike) * 100,
                          volatility: initialTrade.normalVolatility * 10000,
                          startDate: initialTrade.startDate,
                          maturityDate: initialTrade.maturityDate,
                          direction: initialTrade.direction,
                          isCap: initialTrade.isCap,
                        }
                      : initial
                  );
                  setBaseline(undefined);
                }}
              >
                Reset inputs
              </button>
            </div>
          </fieldset>
          <p className="muted">
            The curve is dated 2025-01-02. Dates must fall within its calibrated horizon. Defaults
            use annual fixed and quarterly floating payments for swaps; options use quarterly
            accruals.
          </p>
          {error && (
            <p role="alert" className="error">
              {error}
            </p>
          )}
          {busy && <p role="status">Repricing on the backend...</p>}
        </section>
        <section aria-live="polite">
          <h2>Results & interpretation</h2>
          {result ? (
            <>
              <p className="result-number">{usd(result.npv ?? result.price ?? 0)}</p>
              <p className="muted">
                {terms.instrument === 'swap'
                  ? 'Signed net present value from the selected direction. A positive value is an asset to the holder.'
                  : 'Premium for the purchased cap or floor, summed across quarterly optionlets.'}
              </p>
              <dl className="result-list">
                <dt>DV01</dt>
                <dd>{usd(result.dv01)} / bp</dd>
                {result.parRate !== undefined && (
                  <>
                    <dt>Fair fixed rate</dt>
                    <dd>{(result.parRate * 100).toFixed(4)}%</dd>
                    <dt>Fixed leg PV</dt>
                    <dd>{usd(result.fixedLegPv ?? 0)}</dd>
                    <dt>Floating leg PV</dt>
                    <dd>{usd(result.floatingLegPv ?? 0)}</dd>
                  </>
                )}
                {result.vega !== undefined && (
                  <>
                    <dt>Vega</dt>
                    <dd>{usd(result.vega)} / vol bp</dd>
                  </>
                )}
              </dl>
              {result.parRate !== undefined && (
                <button disabled={busy} onClick={() => update({ rate: result.parRate! * 100 })}>
                  Set contract to par rate
                </button>
              )}
              <p className="explain">
                DV01 = [PV(quotes − 1 bp) − PV(quotes + 1 bp)] / 2. A positive DV01 means the trade
                gains value for a small fall in rates. Vega measures a 1 bp increase in normal
                volatility.
              </p>
              <button
                disabled={busy}
                onClick={() => {
                  setBaseline(result);
                  setPinnedTerms({ ...terms });
                }}
              >
                Pin as comparison
              </button>
              {baseline && (
                <p className="comparison">
                  Pinned value: {usd(baseline.npv ?? baseline.price ?? 0)}
                  <br />
                  <small>
                    {pinnedTerms?.notional.toLocaleString()} USD / {pinnedTerms?.rate}% /{' '}
                    {pinnedTerms?.maturityDate} / {pinnedTerms?.direction} /{' '}
                    {pinnedTerms?.volatility} vol bp
                  </small>
                  <br />
                  Change from pinned:{' '}
                  <strong>
                    {usd((result.npv ?? result.price ?? 0) - (baseline.npv ?? baseline.price ?? 0))}
                  </strong>
                </p>
              )}
              <details>
                <summary>Inspect API request & response</summary>
                <p className="muted">
                  POST /api/v1/pricing/{terms.instrument}. Percentages are divided by 100;
                  volatility basis points by 10,000 before sending.
                </p>
                <pre>{JSON.stringify({ request, response: result }, null, 2)}</pre>
              </details>
            </>
          ) : (
            <div className="empty-state">
              <span>ƒ(x)</span>
              <h3>Your inputs become a valuation here</h3>
              <p>
                Try pricing a 4% payer swap, then raise its fixed rate. The fixed payments grow,
                which lowers its value to the payer.
              </p>
              {baseline && <p>Pinned reference: {usd(baseline.npv ?? baseline.price ?? 0)}</p>}
            </div>
          )}
        </section>
      </div>
      <section>
        <h2>Trace a sensitivity curve</h2>
        <p className="muted">
          Run seven valuations around your current input. This changes the contract rate or
          volatility, keeping the market curve fixed. It differs from the market quote shocks in
          Scenarios.
        </p>
        <div className="actions">
          <label>
            Vary
            <select
              disabled={busy}
              value={axis}
              onChange={(e) => {
                setAxis(e.target.value);
                setSweep([]);
              }}
            >
              <option value="rate">Fixed rate / strike (%)</option>
              {terms.instrument !== 'swap' && (
                <option value="volatility">Normal volatility (bp)</option>
              )}
            </select>
          </label>
          <button disabled={busy} onClick={() => void calculate(true)}>
            Run sensitivity experiment
          </button>
        </div>
        {sweep.length > 0 && (
          <>
            <div className="chart">
              <ResponsiveContainer>
                <LineChart data={sweep}>
                  <CartesianGrid stroke="var(--line)" />
                  <XAxis
                    dataKey="rate"
                    type="number"
                    domain={['dataMin', 'dataMax']}
                    unit={axis === 'rate' ? '%' : ' bp'}
                  />
                  <YAxis />
                  <Tooltip />
                  <Legend />
                  <Line dataKey="value" name="Trade value (USD)" stroke="var(--accent)" />
                </LineChart>
              </ResponsiveContainer>
            </div>
            <details>
              <summary>Show exact experiment values</summary>
              <table>
                <thead>
                  <tr>
                    <th>Input ({axis === 'rate' ? '%' : 'bp'})</th>
                    <th>Value (USD)</th>
                  </tr>
                </thead>
                <tbody>
                  {sweep.map((p) => (
                    <tr key={p.rate}>
                      <td>{p.rate.toFixed(3)}</td>
                      <td>{usd(p.value)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </details>
          </>
        )}
      </section>
      {result?.cashflows && <CashflowTrace flows={result.cashflows} direction={terms.direction} />}
      {result?.optionlets && <OptionletTrace optionlets={result.optionlets} isCap={terms.isCap} />}
      {result && <TradeRiskTrace buckets={result.keyRates} />}
      <Mechanics
        key={terms.instrument}
        topic={terms.instrument === 'swap' ? 'Swap pricing' : 'Cap & floor pricing'}
      />
    </>
  );
}
const guides = [
  {
    title: 'Discounting',
    file: 'DiscountCurve.cs',
    path: 'src/Hedging.Domain/Curves/DiscountCurve.cs',
    formula: 'Zero rate = −log(discount factor) / ACT/365F time',
    text: 'DiscountCurve holds the calibrated pillars and interpolates inside the horizon. Discount factors equal one on the valuation date. Future cash flows are multiplied by their payment-date discount factors. Dates outside the calibrated horizon are rejected.',
    try: 'Use the curve microscope to compare one dollar paid in one year with one paid in ten years. Switch interpolation and inspect a date between pillars.',
  },
  {
    title: 'Dates & schedules',
    file: 'Schedule.cs',
    path: 'src/Hedging.Domain/Dates/Schedule.cs',
    formula: 'Interest amount = notional × rate × year fraction',
    text: 'Schedules are anchored to the original effective date, preserve end-of-month where applicable, and use a short final stub. Modified-following business-day adjustments determine accrual boundaries and payment dates. Defaults use ACT/360 interest accruals and no payment lag.',
    try: 'In the pricing lab, inspect a swap payment. Compare its actual accrual dates and year fraction with a simple quarter-year assumption.',
  },
  {
    title: 'API & cache',
    file: 'CurveService.cs',
    path: 'src/Hedging.Application/CurveService.cs',
    formula: 'HTTP request → stored snapshot → calibrated curve → domain calculation',
    text: 'The application service reads the saved snapshot revision before looking up its calibrated curve in Redis. Cache misses trigger calibration. Curve saves validate calibration before persistence and invalidate the prior revision. Preview calibration bypasses persistence and cache updates.',
    try: 'Inspect the lab API request and response, then compare the selected interpolation and snapshot with the workspace context strip.',
  },
  {
    title: 'Curve construction',
    file: 'CurveBootstrapper.cs',
    path: 'src/Hedging.Domain/Curves/CurveBootstrapper.cs',
    formula: 'Market quotes → calibrated discount factors → zero & forward rates',
    text: 'The bootstrapper solves discount factors so deposits, forwards, and OIS instruments reprice to their input quotes. DiscountCurve interpolates between solved pillars. A discount factor is the value today of one dollar paid on a future date.',
    try: 'Change a single quote in Curves, calibrate, then inspect nearby zero and forward rates.',
  },
  {
    title: 'Swap pricing',
    file: 'SwapPricer.cs',
    path: 'src/Hedging.Domain/Pricing/SwapPricer.cs',
    formula: 'Payer NPV = floating leg PV − fixed leg PV',
    text: 'The fixed leg sums notional × fixed rate × accrual fraction × discount factor. Floating coupons use DF(start) / DF(end) − 1. The par rate is the fixed rate that makes both legs equal. Receive-fixed swaps reverse the NPV sign.',
    try: 'In Pricing lab, price a payer swap, pin the result, and increase the fixed rate by 0.25 percentage points.',
  },
  {
    title: 'Cap & floor pricing',
    file: 'CapFloorPricer.cs',
    path: 'src/Hedging.Domain/Pricing/CapFloorPricer.cs',
    formula: 'Option premium = sum of discounted Bachelier optionlets',
    text: 'Each quarterly accrual is valued with its forward rate, strike, expiry, discount factor, and normal volatility. A cap benefits from higher forward rates; a floor benefits from lower ones. Normal volatility is an absolute rate volatility, rather than a percentage of the forward.',
    try: 'Switch the lab to a cap, then compare 50 and 150 bp of normal volatility.',
  },
  {
    title: 'Bachelier model',
    file: 'Bachelier.cs',
    path: 'src/Hedging.Domain/Pricing/Bachelier.cs',
    formula: 'd = (forward − strike) / (normal volatility × √expiry)',
    text: 'The normal model uses the normal density and cumulative distribution to value each optionlet. It supports negative rates. At zero volatility or expiry it falls back to intrinsic value. Vega is reported per one basis point of normal volatility.',
    try: 'Run a cap strike sweep. Raising the strike reduces the purchased cap premium.',
  },
  {
    title: 'Rate risk',
    file: 'RateRiskCalculator.cs',
    path: 'src/Hedging.Domain/Risk/RateRiskCalculator.cs',
    formula: 'DV01 = [PV(down 1 bp) − PV(up 1 bp)] / 2',
    text: 'The engine bumps input market quotes and recalibrates the curve before repricing. Parallel DV01 bumps all quotes; key-rate DV01 bumps one quote at a time. Key-rate sums can differ slightly from parallel DV01 because of nonlinear effects.',
    try: 'Compare the exposure bars with the P&L from a small positive parallel scenario. P&L is approximately −DV01 × shock in bp.',
  },
  {
    title: 'Scenarios',
    file: 'ScenarioEngine.cs',
    path: 'src/Hedging.Domain/Risk/ScenarioEngine.cs',
    formula: 'Scenario P&L = shocked NPV − base NPV',
    text: 'Parallel shifts move all quotes equally. A steepener lowers the shortest quote and raises the longest, interpolating in tenor months; a flattener reverses those signs. All trades are repriced on one recalibrated shocked curve with unchanged terms and volatility.',
    try: 'Run +25 bp parallel, then a 25 bp steepener. Compare trade-level P&L to see which maturities drive the difference.',
  },
  {
    title: 'Hedge optimizer',
    file: 'HedgeOptimizer.cs',
    path: 'src/Hedging.Domain/Risk/HedgeOptimizer.cs',
    formula: 'Choose w to minimize ||portfolio bucket DV01 + H × w||₂',
    text: 'Each column of H is a par payer swap risk vector. Pivoted, reorthogonalized QR solves the least-squares fit. Signed weights become pay/receive directions with positive notionals. Residual buckets reveal exposure that selected instruments cannot remove.',
    try: 'Compare a 60-month-only hedge to 24,60,120 months. More independent tenors can reduce the residual risk norm.',
  },
];
export function Mechanics({ topic }: { topic?: string }) {
  const [selected, setSelected] = useState(topic ?? guides[0].title);
  const guide = guides.find((g) => g.title === selected) ?? guides[0];
  return (
    <section className="mechanics">
      <p className="eyebrow">UNDER THE SURFACE</p>
      <h2>From input to implementation</h2>
      <div className="guide-layout">
        <div className="guide-menu">
          {guides.map((g) => (
            <button
              aria-pressed={selected === g.title}
              key={g.title}
              onClick={() => setSelected(g.title)}
            >
              {g.title}
            </button>
          ))}
        </div>
        <div>
          <h3>{guide.title}</h3>
          <p className="formula">{guide.formula}</p>
          <p>{guide.text}</p>
          <p className="experiment">
            <strong>Try it:</strong> {guide.try}
          </p>
          <details>
            <summary>Read the implementation · {guide.file}</summary>
            <p className="muted">
              {guide.path} · bundled source snapshot; refresh with tools/export-sources.ps1 after
              backend changes.
            </p>
            <SourceCode source={sources[guide.file as keyof typeof sources]} />
          </details>
        </div>
      </div>
    </section>
  );
}
