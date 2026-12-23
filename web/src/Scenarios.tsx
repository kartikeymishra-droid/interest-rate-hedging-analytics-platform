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
  ReferenceLine,
} from 'recharts';
import {
  api,
  SNAPSHOT,
  PORTFOLIO,
  type Curve,
  type Risk,
  type Scenario,
  type Hedge,
  tenor,
  percent,
  money,
  downloadCsv,
} from './model';
import { PanelHeading, Metric, Empty, ErrorMessage, Help } from './ui';
import { StressLab } from './StressLab';
export function Scenarios({
  curve,
  risk,
  interpolation,
}: {
  curve: Curve;
  risk: Risk;
  interpolation: string;
}) {
  const [kind, setKind] = useState('parallel'),
    [shock, setShock] = useState(25),
    [custom, setCustom] = useState(curve.inputs.map(() => 0)),
    [result, setResult] = useState<Scenario>(),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(''),
    [pinned, setPinned] = useState<{ result: Scenario; label: string }>();
  function clear() {
    setResult(undefined);
    setError('');
  }
  const label =
    kind === 'custom'
      ? 'Custom pillar shocks'
      : `${kind[0].toUpperCase()}${kind.slice(1)} / ${shock > 0 ? '+' : ''}${shock} bp`;
  async function run() {
    setBusy(true);
    setError('');
    setResult(undefined);
    try {
      setResult(
        await api<Scenario>(`portfolios/${PORTFOLIO}/scenario`, 'POST', {
          snapshotId: SNAPSHOT,
          interpolation,
          kind,
          magnitudeBasisPoints: shock,
          customBasisPoints: kind === 'custom' ? custom : undefined,
        })
      );
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  const shape = curve.inputs.map((q, i) => ({
    tenor: tenor(q.tenorMonths),
    shock:
      kind === 'custom'
        ? custom[i]
        : kind === 'parallel'
          ? shock
          : (kind === 'steepener' ? 1 : -1) *
            shock *
            ((2 * (q.tenorMonths - curve.inputs[0].tenorMonths)) /
              (curve.inputs[curve.inputs.length - 1].tenorMonths - curve.inputs[0].tenorMonths) -
              1),
  }));
  return (
    <>
      <div className="two-column">
        <section>
          <PanelHeading
            eyebrow="SHOCK DESIGN"
            title="Move the market"
            description="Choose how quotes move, then reprice the saved portfolio. Contract terms and volatility stay fixed."
          />
          <fieldset disabled={busy}>
            <label>
              Curve shock
              <select
                value={kind}
                onChange={(e) => {
                  setKind(e.target.value);
                  clear();
                }}
              >
                <option value="parallel">Parallel / all quotes equally</option>
                <option value="steepener">Steepener / short down, long up</option>
                <option value="flattener">Flattener / short up, long down</option>
                <option value="custom">Custom / each pillar separately</option>
              </select>
            </label>
            {kind !== 'custom' ? (
              <>
                <div className="actions presets">
                  {[-100, -25, 0, 25, 100].map((n) => (
                    <button
                      aria-pressed={shock === n}
                      key={n}
                      onClick={() => {
                        setShock(n);
                        clear();
                      }}
                    >
                      {n > 0 ? '+' : ''}
                      {n} bp
                    </button>
                  ))}
                </div>
                <label>
                  Shock magnitude (basis points)
                  <input
                    type="number"
                    step="any"
                    value={shock}
                    onChange={(e) => {
                      setShock(Number(e.target.value));
                      clear();
                    }}
                  />
                </label>
                <input
                  aria-label="Shock magnitude slider"
                  type="range"
                  min="-200"
                  max="200"
                  step="5"
                  value={shock}
                  onChange={(e) => {
                    setShock(Number(e.target.value));
                    clear();
                  }}
                />
              </>
            ) : (
              <div className="custom-shocks">
                {curve.inputs.map((q, i) => (
                  <label key={q.tenorMonths}>
                    {tenor(q.tenorMonths)} shock (bp)
                    <input
                      type="number"
                      step="any"
                      value={custom[i]}
                      onChange={(e) => {
                        setCustom(custom.map((v, j) => (i === j ? Number(e.target.value) : v)));
                        clear();
                      }}
                    />
                  </label>
                ))}
              </div>
            )}
            <div className="actions">
              <button className="primary" onClick={() => void run()}>
                {busy ? 'Repricing portfolio...' : 'Run scenario'}
              </button>
              <button
                onClick={() => {
                  setShock(0);
                  setCustom(curve.inputs.map(() => 0));
                  clear();
                }}
              >
                Zero shocks
              </button>
            </div>
          </fieldset>
          <ErrorMessage message={error} />
          <Help title="What does +25 bp mean?">
            <p>
              25 basis points equals 0.25 percentage points, so a 4.00% quote becomes 4.25% under a
              +25 bp parallel shock. Steepeners and flatteners apply the magnitude at the curve
              endpoints, interpolating by tenor months. A negative magnitude reverses the shape.
            </p>
          </Help>
        </section>
        <section>
          <PanelHeading
            eyebrow="BEFORE YOU RUN"
            title="Preview the shock shape"
            description="Change to each market quote, in basis points."
          />
          <div className="chart">
            <ResponsiveContainer>
              <BarChart data={shape}>
                <CartesianGrid stroke="var(--line)" vertical={false} />
                <XAxis dataKey="tenor" />
                <YAxis unit=" bp" />
                <ReferenceLine y={0} stroke="var(--muted)" />
                <Tooltip />
                <Bar
                  name="Quote shock (bp)"
                  dataKey="shock"
                  fill="var(--blue)"
                  radius={[3, 3, 0, 0]}
                />
              </BarChart>
            </ResponsiveContainer>
          </div>
          <p className="explain">
            The engine changes the input quotes and rebuilds the curve. It does not add this shock
            directly to the displayed zero rates.
          </p>
        </section>
      </div>
      <section>
        <PanelHeading
          eyebrow="SCENARIO RESULTS"
          title={result ? label : 'What happens to your positions?'}
          action={
            result && <button onClick={() => setPinned({ result, label })}>Pin scenario</button>
          }
        />
        {result ? (
          <>
            <div className="metrics three">
              <Metric
                label="Base value"
                value={money(result.baseNpv)}
                detail="Portfolio on the saved curve"
              />
              <Metric
                label="Shocked value"
                value={money(result.shockedNpv)}
                detail="Portfolio on the rebuilt curve"
              />
              <Metric
                label="Scenario P&L"
                value={money(result.pnl)}
                detail="Shocked NPV minus base NPV"
                tone={result.pnl < 0 ? 'loss' : 'gain'}
              />
            </div>
            {kind === 'parallel' && (
              <p className="explain">
                DV01 estimate: <strong>{money(-risk.dv01 * shock)}</strong>. Full repricing:{' '}
                <strong>{money(result.pnl)}</strong>. Difference:{' '}
                {money(result.pnl + risk.dv01 * shock)}. The approximation is most useful for small
                shifts.
              </p>
            )}
            {pinned && (
              <p className="comparison">
                Pinned: <strong>{pinned.label}</strong> / P&amp;L {money(pinned.result.pnl)}.
                Current P&amp;L differs by <strong>{money(result.pnl - pinned.result.pnl)}</strong>.{' '}
                <button className="quiet" onClick={() => setPinned(undefined)}>
                  Clear comparison
                </button>
              </p>
            )}
            <div className="chart">
              <ResponsiveContainer>
                <BarChart data={result.trades.map((t) => ({ name: t.name, pnl: t.pnl }))}>
                  <CartesianGrid stroke="var(--line)" vertical={false} />
                  <XAxis dataKey="name" hide />
                  <YAxis />
                  <Tooltip />
                  <ReferenceLine y={0} stroke="var(--muted)" />
                  <Bar name="Trade P&L (USD)" dataKey="pnl" fill="var(--accent)" />
                </BarChart>
              </ResponsiveContainer>
            </div>
            <div className="table">
              <table>
                <thead>
                  <tr>
                    <th>Position</th>
                    <th className="numeric">Base NPV</th>
                    <th className="numeric">Shocked NPV</th>
                    <th className="numeric">P&amp;L</th>
                  </tr>
                </thead>
                <tbody>
                  {[...result.trades]
                    .sort((a, b) => Math.abs(b.pnl) - Math.abs(a.pnl))
                    .map((t) => (
                      <tr key={t.id}>
                        <td>{t.name}</td>
                        <td className="numeric">{money(t.baseNpv)}</td>
                        <td className="numeric">{money(t.shockedNpv)}</td>
                        <td className={'numeric ' + (t.pnl < 0 ? 'negative' : 'positive')}>
                          {money(t.pnl)}
                        </td>
                      </tr>
                    ))}
                </tbody>
              </table>
            </div>
            <div className="actions">
              <button
                onClick={() =>
                  downloadCsv(
                    'scenario-results.csv',
                    ['Position', 'Base NPV', 'Shocked NPV', 'PnL'],
                    result.trades.map((t) => [t.name, t.baseNpv, t.shockedNpv, t.pnl])
                  )
                }
              >
                Export result
              </button>
            </div>
          </>
        ) : (
          <Empty title="Design a shock, then run the scenario">
            Try a +25 bp parallel shift first. The resulting P&amp;L shows how the full portfolio
            reacts to higher market rates.
          </Empty>
        )}
      </section>
      <StressLab
        snapshotId={SNAPSHOT}
        portfolioId={PORTFOLIO}
        interpolation={interpolation}
        dv01={risk.dv01}
      />
    </>
  );
}
export function Hedges({
  curve,
  risk,
  interpolation,
}: {
  curve: Curve;
  risk: Risk;
  interpolation: string;
}) {
  const [selected, setSelected] = useState([24, 60, 120]),
    [result, setResult] = useState<Hedge>(),
    [busy, setBusy] = useState(false),
    [error, setError] = useState('');
  const choices = Array.from(
    new Set(
      [12, 24, 36, 60, 84, 120, 180, 240, 360].filter(
        (m) => m <= curve.inputs[curve.inputs.length - 1].tenorMonths
      )
    )
  );
  function choose(values: number[]) {
    setSelected(values);
    setResult(undefined);
    setError('');
  }
  async function run() {
    setBusy(true);
    setError('');
    setResult(undefined);
    try {
      setResult(
        await api<Hedge>(`portfolios/${PORTFOLIO}/hedge`, 'POST', {
          snapshotId: SNAPSHOT,
          interpolation,
          tenorMonths: selected,
        })
      );
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  const reduction =
    result && result.initialNorm > 0 ? 100 * (1 - result.residualNorm / result.initialNorm) : 0;
  return (
    <>
      <section>
        <PanelHeading
          eyebrow="HEDGE DESIGN"
          title="Choose instruments that offset exposure"
          description="Fit par swaps to the portfolio’s bucketed DV01. A positive notional and explicit direction describe each recommendation."
        />
        <fieldset disabled={busy}>
          <div className="actions presets">
            <button onClick={() => choose([60])}>One swap / 5Y</button>
            <button onClick={() => choose([24, 60, 120])}>Three swaps / 2Y, 5Y, 10Y</button>
            <button onClick={() => choose([])}>Clear selection</button>
          </div>
          <div className="tenor-options">
            {choices.map((m) => (
              <label key={m}>
                <input
                  type="checkbox"
                  checked={selected.includes(m)}
                  onChange={(e) =>
                    choose(
                      e.target.checked
                        ? [...selected, m].sort((a, b) => a - b)
                        : selected.filter((x) => x !== m)
                    )
                  }
                />
                <span>{tenor(m)}</span>
              </label>
            ))}
          </div>
          <div className="actions">
            <button className="primary" disabled={!selected.length} onClick={() => void run()}>
              {busy ? 'Fitting hedge...' : `Calculate ${selected.length}-instrument hedge`}
            </button>
            <span className="muted">
              Selected: {selected.map(tenor).join(', ') || 'choose at least one tenor'}
            </span>
          </div>
        </fieldset>
        <ErrorMessage message={error} />
      </section>
      {result ? (
        <>
          <div className="metrics three">
            <Metric
              label="Initial risk norm"
              value={money(result.initialNorm)}
              detail="L2 norm of portfolio bucket DV01"
            />
            <Metric
              label="Residual risk norm"
              value={money(result.residualNorm)}
              detail="Exposure left after the fitted hedge"
            />
            <Metric
              label="Risk norm reduction"
              value={reduction.toFixed(1) + '%'}
              detail="Reduction for this bucket-risk measure"
              tone="gain"
            />
          </div>
          <section>
            <PanelHeading
              title="Recommended par swaps"
              description="Analytical recommendations only. These positions are not added to the portfolio."
              action={
                <button
                  onClick={() =>
                    downloadCsv(
                      'hedge-recommendations.csv',
                      ['Tenor months', 'Direction', 'Notional USD', 'Par rate (decimal)'],
                      result.hedges.map((h) => [h.tenorMonths, h.direction, h.notional, h.parRate])
                    )
                  }
                >
                  Export hedge
                </button>
              }
            />
            <div className="table">
              <table>
                <thead>
                  <tr>
                    <th>Tenor</th>
                    <th>Direction</th>
                    <th className="numeric">Notional</th>
                    <th>Par rate</th>
                  </tr>
                </thead>
                <tbody>
                  {result.hedges.map((h) => (
                    <tr key={h.tenorMonths}>
                      <td>
                        <strong>{tenor(h.tenorMonths)}</strong>
                      </td>
                      <td>
                        <span className="badge">
                          {h.direction === 'payFixed' ? 'Pay fixed' : 'Receive fixed'}
                        </span>
                      </td>
                      <td className="numeric">{money(h.notional)}</td>
                      <td>{percent(h.parRate)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
          </section>
          <section>
            <PanelHeading
              title="Before & after: every risk bucket"
              description="A smaller overall norm can still leave individual buckets exposed. Inspect their signs and sizes."
            />
            <div className="chart">
              <ResponsiveContainer>
                <BarChart
                  data={result.residualRisk.map((b, i) => ({
                    tenor: tenor(b.tenorMonths),
                    before: risk.keyRates[i]?.dv01 ?? 0,
                    after: b.dv01,
                  }))}
                >
                  <CartesianGrid stroke="var(--line)" vertical={false} />
                  <XAxis dataKey="tenor" />
                  <YAxis />
                  <Tooltip />
                  <Legend />
                  <ReferenceLine y={0} stroke="var(--muted)" />
                  <Bar name="Before (USD/bp)" dataKey="before" fill="var(--blue)" />
                  <Bar name="After (USD/bp)" dataKey="after" fill="var(--accent)" />
                </BarChart>
              </ResponsiveContainer>
            </div>
            <details>
              <summary>Show exact residual exposures</summary>
              <table>
                <thead>
                  <tr>
                    <th>Tenor</th>
                    <th>Before (USD/bp)</th>
                    <th>After (USD/bp)</th>
                  </tr>
                </thead>
                <tbody>
                  {result.residualRisk.map((b, i) => (
                    <tr key={b.tenorMonths}>
                      <td>{tenor(b.tenorMonths)}</td>
                      <td>{money(risk.keyRates[i]?.dv01 ?? 0, 2)}</td>
                      <td>{money(b.dv01, 2)}</td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </details>
          </section>
        </>
      ) : (
        <section>
          <Empty title="Select tenors to see a hedge">
            Start with one 5Y swap. Then add 2Y and 10Y swaps to see how a broader instrument set
            changes residual exposure.
          </Empty>
        </section>
      )}
      <Help title="How does the optimizer choose sizes?">
        <p>
          The engine builds a risk vector for a one-million-notional par payer swap at each selected
          tenor. Pivoted QR solves the least-squares fit against portfolio bucket risk. Negative
          weights become receive-fixed trades. Dependent columns are rejected because they cannot
          give stable, independent hedge sizes.
        </p>
      </Help>
    </>
  );
}
