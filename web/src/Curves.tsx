import { useState } from 'react';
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
import { api, type Curve, type Quote, SNAPSHOT, tenor, percent, downloadCsv } from './model';
import { PanelHeading, ErrorMessage, Help } from './ui';
export function Curves({
  curve,
  interpolation,
  onSaved,
}: {
  curve: Curve;
  interpolation: string;
  onSaved: () => Promise<void>;
}) {
  const [quotes, setQuotes] = useState<Quote[]>(curve.inputs),
    [preview, setPreview] = useState<Curve>(),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(''),
    [metric, setMetric] = useState('zeroRate'),
    [month, setMonth] = useState(60),
    [shift, setShift] = useState(25);
  const dirty = JSON.stringify(quotes) !== JSON.stringify(curve.inputs);
  const shown = preview ?? curve,
    node = shown.points[Math.min(month, shown.points.length) - 1];
  const data = shown.points.map((point, index) => ({
    years: point.tenorYears,
    value:
      metric === 'discountFactor'
        ? point.discountFactor
        : point[metric as 'zeroRate' | 'forwardRate'] * 100,
    saved:
      metric === 'discountFactor'
        ? curve.points[index].discountFactor
        : curve.points[index][metric as 'zeroRate' | 'forwardRate'] * 100,
  }));
  function edit(next: Quote[]) {
    setQuotes(next);
    setPreview(undefined);
    setError('');
  }
  async function build(save = false) {
    setBusy(true);
    setError('');
    try {
      const result = await api<Curve>(save ? 'curves/build' : 'curves/preview', 'POST', {
        snapshotId: SNAPSHOT,
        name: curve.name,
        valuationDate: curve.valuationDate,
        inputs: quotes,
        interpolation,
      });
      if (save) {
        await onSaved();
      } else setPreview(result);
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  return (
    <>
      <div className="two-column curve-workspace">
        <section>
          <PanelHeading
            eyebrow="MARKET INPUTS"
            title="Shape the curve"
            description="Edit a pillar or shift the strip. Preview changes before saving them to the portfolio."
            action={
              <span className={'badge ' + (dirty ? 'amber' : '')}>
                {dirty ? 'Unsaved draft' : 'Saved quotes'}
              </span>
            }
          />
          <fieldset disabled={busy}>
            <div className="shift-control">
              <label>
                Parallel shift (bp)
                <input
                  type="number"
                  step="5"
                  value={shift}
                  onChange={(e) => setShift(Number(e.target.value))}
                />
              </label>
              <button
                onClick={() => edit(quotes.map((q) => ({ ...q, rate: q.rate + shift / 10000 })))}
              >
                Apply to draft
              </button>
              <button className="quiet" onClick={() => edit(curve.inputs)}>
                Reset
              </button>
            </div>
            <div className="table quote-table">
              <table>
                <thead>
                  <tr>
                    <th>Pillar</th>
                    <th>Instrument</th>
                    <th>Quote (%)</th>
                    <th>Δ bp</th>
                  </tr>
                </thead>
                <tbody>
                  {quotes.map((q, i) => (
                    <tr key={q.tenorMonths}>
                      <td>
                        <strong>{tenor(q.tenorMonths)}</strong>
                      </td>
                      <td>
                        <span className="muted">
                          {q.instrument === 'oisSwap'
                            ? 'OIS swap'
                            : q.instrument === 'deposit'
                              ? 'Deposit'
                              : 'Forward'}
                        </span>
                      </td>
                      <td>
                        <input
                          aria-label={`${tenor(q.tenorMonths)} quote percent`}
                          type="number"
                          step="0.001"
                          value={Number((q.rate * 100).toFixed(6))}
                          onChange={(e) =>
                            edit(
                              quotes.map((p, j) =>
                                i === j ? { ...p, rate: Number(e.target.value) / 100 } : p
                              )
                            )
                          }
                        />
                      </td>
                      <td className="numeric">
                        {((q.rate - curve.inputs[i].rate) * 10000).toFixed(1)}
                      </td>
                    </tr>
                  ))}
                </tbody>
              </table>
            </div>
            <div className="actions">
              <button className="primary" disabled={!dirty} onClick={() => void build()}>
                {busy ? 'Calibrating...' : 'Preview calibration'}
              </button>
              <button disabled={!preview || !dirty} onClick={() => void build(true)}>
                Save to portfolio
              </button>
            </div>
          </fieldset>
          <ErrorMessage message={error} />
          <p className="muted small">
            Preview is calculated in memory. Saving updates this snapshot and revalues portfolio
            analytics. Neither action changes the contract terms of your trades.
          </p>
        </section>
        <div>
          <section>
            <PanelHeading
              eyebrow={preview ? 'DRAFT PREVIEW / UNSAVED' : 'CALIBRATED OUTPUT'}
              title="Term structure"
              description={
                preview
                  ? 'Compare your draft with the saved curve.'
                  : 'Explore what the quote strip implies about future rates.'
              }
            />
            <div className="segmented">
              {[
                ['zeroRate', 'Zero rates'],
                ['forwardRate', 'Forwards'],
                ['discountFactor', 'Discount factors'],
              ].map(([id, label]) => (
                <button key={id} aria-pressed={metric === id} onClick={() => setMetric(id)}>
                  {label}
                </button>
              ))}
            </div>
            <div className="chart">
              <ResponsiveContainer>
                <LineChart data={data}>
                  <CartesianGrid stroke="var(--line)" vertical={false} />
                  <XAxis dataKey="years" unit="Y" minTickGap={30} />
                  <YAxis
                    domain={['auto', 'auto']}
                    unit={metric === 'discountFactor' ? '' : '%'}
                    width={62}
                  />
                  <Tooltip />
                  <Legend />
                  <Line
                    dataKey="value"
                    name={preview ? 'Draft' : 'Saved curve'}
                    stroke="var(--accent)"
                    dot={false}
                    strokeWidth={2}
                  />
                  {preview && (
                    <Line
                      dataKey="saved"
                      name="Saved"
                      stroke="var(--blue)"
                      dot={false}
                      strokeDasharray="5 4"
                    />
                  )}
                </LineChart>
              </ResponsiveContainer>
            </div>
            <button
              className="quiet"
              onClick={() =>
                downloadCsv(
                  'sofr-curve.csv',
                  [
                    'Date',
                    'Tenor years',
                    'Zero rate (decimal)',
                    'Forward rate (decimal)',
                    'Discount factor',
                  ],
                  shown.points.map((p) => [
                    p.date,
                    p.tenorYears,
                    p.zeroRate,
                    p.forwardRate,
                    p.discountFactor,
                  ])
                )
              }
            >
              Export displayed curve
            </button>
          </section>
          <section>
            <PanelHeading eyebrow="CURVE MICROSCOPE" title="What is a future dollar worth?" />
            <label>
              Inspect maturity: {tenor(month)}
              <input
                type="range"
                min="1"
                max={shown.points.length}
                value={month}
                onChange={(e) => setMonth(Number(e.target.value))}
              />
            </label>
            {node && (
              <>
                <div className="node-metrics">
                  <div>
                    <small>ZERO RATE</small>
                    <strong>{percent(node.zeroRate)}</strong>
                  </div>
                  <div>
                    <small>FORWARD RATE</small>
                    <strong>{percent(node.forwardRate)}</strong>
                  </div>
                  <div>
                    <small>DISCOUNT FACTOR</small>
                    <strong>{node.discountFactor.toFixed(6)}</strong>
                  </div>
                </div>
                <p className="explain">
                  One dollar received on <strong>{node.date}</strong> is worth{' '}
                  <strong>${node.discountFactor.toFixed(4)}</strong> on the valuation date. The
                  forward rate shown covers the preceding monthly curve interval.
                </p>
              </>
            )}
            <Help title="Why do the two interpolation choices differ?">
              <p>
                Log-linear discount interpolation joins the logarithms of discount factors.
                Linear-zero interpolation joins continuously compounded zero rates. Both pass
                through the calibrated pillars but can imply different values between them.
              </p>
            </Help>
          </section>
        </div>
      </div>
    </>
  );
}
