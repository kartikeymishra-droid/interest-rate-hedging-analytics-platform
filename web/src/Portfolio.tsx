import { useState, useRef, useEffect, type FormEvent } from 'react';
import {
  ResponsiveContainer,
  BarChart,
  Bar,
  LineChart,
  Line,
  XAxis,
  YAxis,
  Tooltip,
  CartesianGrid,
} from 'recharts';
import {
  api,
  PORTFOLIO,
  type Trade,
  type Risk,
  type Curve,
  contract,
  money,
  compact,
  percent,
  tenor,
  downloadCsv,
} from './model';
import { Icon, PanelHeading, Metric, Empty, ErrorMessage, Help } from './ui';
export function Overview({
  curve,
  risk,
  trades,
  navigate,
}: {
  curve: Curve;
  risk: Risk;
  trades: Trade[];
  navigate: (tab: string) => void;
}) {
  const gross = trades.reduce((s, t) => s + t.notional, 0),
    largest = [...risk.keyRates].sort((a, b) => Math.abs(b.dv01) - Math.abs(a.dv01))[0];
  const mix = ['Pay fixed', 'Receive fixed', 'Cap', 'Floor'].map((name) => ({
    name,
    notional: trades.filter((t) => contract(t) === name).reduce((s, t) => s + t.notional, 0),
  }));
  const contributions = risk.trades
    .map((t) => ({ ...t, shortName: t.name.length > 28 ? t.name.slice(0, 26) + '...' : t.name }))
    .sort((a, b) => Math.abs(b.npv) - Math.abs(a.npv));
  return (
    <>
      <section className="welcome">
        <div>
          <p className="eyebrow">YOUR RATES WORKBENCH</p>
          <h2>
            Understand the exposure.
            <br />
            Then test your ideas.
          </h2>
          <p>
            Explore a USD portfolio from market quotes to cash flows, risk, and hedges. Every
            experiment uses the same illustrative SOFR snapshot.
          </p>
          <button className="primary" onClick={() => navigate('Pricing lab')}>
            Open the pricing lab <Icon name="arrow" size={16} />
          </button>
        </div>
        <div className="pipeline">
          <span>
            01 <b>Market quotes</b>
            <small>Observed instrument rates</small>
          </span>
          <span>
            02 <b>Discount curve</b>
            <small>Value future cash flows today</small>
          </span>
          <span>
            03 <b>Price & risk</b>
            <small>Reprice under changed inputs</small>
          </span>
        </div>
      </section>
      <div className="metrics four">
        <Metric
          label="Portfolio value"
          value={money(risk.npv)}
          detail="Signed NPV across saved positions"
        />
        <Metric
          label="Parallel DV01"
          value={money(risk.dv01)}
          detail="USD gained for a small 1 bp decline"
        />
        <Metric
          label="Gross notional"
          value={'$' + compact(gross)}
          detail={`${trades.length} saved reference amounts`}
        />
        <Metric
          label="Largest risk bucket"
          value={largest ? tenor(largest.tenorMonths) : '—'}
          detail={largest ? `${money(largest.dv01)} per bp at this pillar` : 'No exposure loaded'}
        />
      </div>
      <div className="two-column">
        <section>
          <PanelHeading
            eyebrow="MARKET"
            title="SOFR curve"
            description="Continuously compounded zero rates (%)"
            action={
              <button className="quiet" onClick={() => navigate('Curves')}>
                Explore <Icon name="arrow" size={15} />
              </button>
            }
          />
          <div className="chart">
            <ResponsiveContainer>
              <LineChart
                data={curve.points.map((p) => ({ years: p.tenorYears, rate: p.zeroRate * 100 }))}
              >
                <CartesianGrid stroke="var(--line)" vertical={false} />
                <XAxis dataKey="years" unit="Y" minTickGap={30} />
                <YAxis domain={['auto', 'auto']} unit="%" />
                <Tooltip />
                <Line
                  name="Zero rate (%)"
                  dataKey="rate"
                  stroke="var(--accent)"
                  strokeWidth={2}
                  dot={false}
                />
              </LineChart>
            </ResponsiveContainer>
          </div>
        </section>
        <section>
          <PanelHeading
            eyebrow="EXPOSURE"
            title="Where the rate risk sits"
            description="Key-rate DV01 in USD per basis point"
            action={
              <button className="quiet" onClick={() => navigate('Hedges')}>
                Hedge <Icon name="arrow" size={15} />
              </button>
            }
          />
          <div className="chart">
            <ResponsiveContainer>
              <BarChart data={risk.keyRates.map((k) => ({ ...k, label: tenor(k.tenorMonths) }))}>
                <CartesianGrid stroke="var(--line)" vertical={false} />
                <XAxis dataKey="label" />
                <YAxis tickFormatter={compact} />
                <Tooltip />
                <Bar
                  name="DV01 (USD/bp)"
                  dataKey="dv01"
                  fill="var(--accent)"
                  radius={[3, 3, 0, 0]}
                />
              </BarChart>
            </ResponsiveContainer>
          </div>
        </section>
      </div>
      <div className="two-column">
        <section>
          <PanelHeading
            eyebrow="POSITIONS"
            title="Contract mix"
            description="Gross notional by contract direction; this is size, not risk."
          />
          {mix.map((m) => (
            <div className="allocation" key={m.name}>
              <div>
                <span>{m.name}</span>
                <strong>{money(m.notional)}</strong>
              </div>
              <div className="track">
                <span style={{ width: `${gross ? (100 * m.notional) / gross : 0}%` }} />
              </div>
            </div>
          ))}
        </section>
        <section>
          <PanelHeading
            eyebrow="VALUATION"
            title="Largest value contributors"
            description="Sorted by absolute trade NPV"
          />
          <div className="table">
            <table>
              <thead>
                <tr>
                  <th>Trade</th>
                  <th className="numeric">NPV</th>
                </tr>
              </thead>
              <tbody>
                {contributions.slice(0, 5).map((t) => (
                  <tr key={t.id}>
                    <td>{t.name}</td>
                    <td className={'numeric ' + (t.npv < 0 ? 'negative' : 'positive')}>
                      {money(t.npv)}
                    </td>
                  </tr>
                ))}
              </tbody>
            </table>
          </div>
          <button className="quiet" onClick={() => navigate('Trades')}>
            View all positions <Icon name="arrow" size={15} />
          </button>
        </section>
      </div>
      <section>
        <PanelHeading title="Three experiments worth trying" />
        <div className="journey">
          <button onClick={() => navigate('Pricing lab')}>
            <span className="step-number">01</span>
            <strong>Find the fair swap rate</strong>Price a swap and set its fixed rate to the
            reported par rate. Its NPV should approach zero.
          </button>
          <button onClick={() => navigate('Scenarios')}>
            <span className="step-number">02</span>
            <strong>Test the limits of DV01</strong>Compare estimated and actual P&amp;L for small
            and large parallel shocks.
          </button>
          <button onClick={() => navigate('Hedges')}>
            <span className="step-number">03</span>
            <strong>Fit a better hedge</strong>Compare one swap tenor with three, then inspect the
            residual buckets.
          </button>
        </div>
      </section>
    </>
  );
}
const empty: Omit<Trade, 'id'> = {
  name: '',
  type: 'swap',
  notional: 1000000,
  startDate: '2025-04-02',
  maturityDate: '2030-01-02',
  fixedRate: 0.04,
  strike: 0.04,
  direction: 'payFixed',
  isCap: true,
  normalVolatility: 0.01,
};
export function Trades({
  trades,
  risk,
  onSaved,
  onExplore,
}: {
  trades: Trade[];
  risk: Risk;
  onSaved: () => Promise<void>;
  onExplore: (trade: Trade) => void;
}) {
  const [query, setQuery] = useState(''),
    [filter, setFilter] = useState('all'),
    [sort, setSort] = useState('name'),
    [draft, setDraft] = useState<Trade | Omit<Trade, 'id'>>(),
    [deleting, setDeleting] = useState<Trade>(),
    [busy, setBusy] = useState(false),
    [error, setError] = useState(''),
    [notice, setNotice] = useState('');
  const dialog = useRef<HTMLDialogElement>(null),
    deleteDialog = useRef<HTMLDialogElement>(null);
  useEffect(() => {
    if (draft) dialog.current?.showModal();
    else dialog.current?.close();
  }, [Boolean(draft)]);
  useEffect(() => {
    if (deleting) deleteDialog.current?.showModal();
    else deleteDialog.current?.close();
  }, [Boolean(deleting)]);
  const values = new Map(risk.trades.map((t) => [t.id, t.npv]));
  const visible = trades
    .filter(
      (t) =>
        (filter === 'all' || contract(t) === filter) &&
        `${t.name} ${contract(t)} ${t.maturityDate}`.toLowerCase().includes(query.toLowerCase())
    )
    .sort((a, b) =>
      sort === 'notional'
        ? b.notional - a.notional
        : sort === 'npv'
          ? (values.get(b.id) ?? 0) - (values.get(a.id) ?? 0)
          : sort === 'maturity'
            ? a.maturityDate.localeCompare(b.maturityDate)
            : a.name.localeCompare(b.name)
    );
  async function save(event: FormEvent) {
    event.preventDefault();
    if (!draft) return;
    setBusy(true);
    setError('');
    try {
      const id = 'id' in draft ? draft.id : undefined;
      await api(id ? 'trades/' + id : 'trades', id ? 'PUT' : 'POST', {
        ...draft,
        portfolioId: PORTFOLIO,
      });
      await onSaved();
      setDraft(undefined);
      setNotice('Position saved. Portfolio values have been refreshed.');
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  async function remove() {
    if (!deleting) return;
    setBusy(true);
    setError('');
    try {
      await api('trades/' + deleting.id, 'DELETE');
      await onSaved();
      setDeleting(undefined);
      setNotice('Position deleted and portfolio revalued.');
    } catch (e) {
      setError(e instanceof Error ? e.message : String(e));
    } finally {
      setBusy(false);
    }
  }
  function patch(change: Partial<Trade>) {
    setDraft(draft ? { ...draft, ...change } : draft);
  }
  return (
    <>
      <section>
        <PanelHeading
          eyebrow="SAVED PORTFOLIO"
          title="Positions"
          description="Manage contract terms or send a position to the lab for an unsaved experiment."
          action={
            <button
              className="primary"
              onClick={() => {
                setError('');
                setDraft({ ...empty });
              }}
            >
              + Add position
            </button>
          }
        />
        <div className="table-tools">
          <label className="search-label">
            Search positions
            <input
              type="search"
              placeholder="Name, direction, or maturity..."
              value={query}
              onChange={(e) => setQuery(e.target.value)}
            />
          </label>
          <label>
            Contract
            <select value={filter} onChange={(e) => setFilter(e.target.value)}>
              <option value="all">All contracts</option>
              {['Pay fixed', 'Receive fixed', 'Cap', 'Floor'].map((t) => (
                <option key={t}>{t}</option>
              ))}
            </select>
          </label>
          <label>
            Sort by
            <select value={sort} onChange={(e) => setSort(e.target.value)}>
              <option value="name">Name</option>
              <option value="notional">Notional: largest</option>
              <option value="npv">NPV: highest</option>
              <option value="maturity">Maturity: earliest</option>
            </select>
          </label>
          <button
            className="quiet"
            onClick={() =>
              downloadCsv(
                'portfolio-positions.csv',
                [
                  'Name',
                  'Contract',
                  'Notional USD',
                  'Start',
                  'Maturity',
                  'Fixed rate',
                  'Strike',
                  'Normal volatility',
                  'NPV USD',
                ],
                visible.map((t) => [
                  t.name,
                  contract(t),
                  t.notional,
                  t.startDate,
                  t.maturityDate,
                  t.fixedRate,
                  t.strike,
                  t.normalVolatility,
                  values.get(t.id) ?? '',
                ])
              )
            }
          >
            Export CSV
          </button>
        </div>
        {notice && (
          <p className="success" role="status">
            {notice}
          </p>
        )}
        <div className="table">
          <table>
            <thead>
              <tr>
                <th>Position</th>
                <th>Contract</th>
                <th className="numeric">Notional</th>
                <th>Fixed / strike</th>
                <th>Maturity</th>
                <th className="numeric">NPV</th>
                <th>Actions</th>
              </tr>
            </thead>
            <tbody>
              {visible.map((t) => (
                <tr key={t.id}>
                  <td>
                    <strong>{t.name}</strong>
                    <small className="cell-subtitle">Starts {t.startDate}</small>
                  </td>
                  <td>
                    <span className="badge">{contract(t)}</span>
                  </td>
                  <td className="numeric">{money(t.notional)}</td>
                  <td>{percent(t.type === 'swap' ? t.fixedRate : t.strike)}</td>
                  <td>{t.maturityDate}</td>
                  <td
                    className={'numeric ' + ((values.get(t.id) ?? 0) < 0 ? 'negative' : 'positive')}
                  >
                    {values.has(t.id) ? money(values.get(t.id)!) : 'Outside portfolio'}
                  </td>
                  <td>
                    <div className="row-actions">
                      <button onClick={() => onExplore(t)}>Explore</button>
                      <button
                        onClick={() => {
                          setError('');
                          setDraft({ ...t });
                        }}
                      >
                        Edit
                      </button>
                      <button
                        className="danger-quiet"
                        aria-label={`Delete ${t.name}`}
                        onClick={() => {
                          setError('');
                          setDeleting(t);
                        }}
                      >
                        Delete
                      </button>
                    </div>
                  </td>
                </tr>
              ))}
            </tbody>
          </table>
        </div>
        {visible.length === 0 && (
          <Empty title="No matching positions">
            Try another search or add your first position.
          </Empty>
        )}
        <p className="muted small">
          Showing {visible.length} of {trades.length} saved positions. Gross notional does not
          measure net exposure.
        </p>
      </section>
      <Help title="How are trades represented in the code?">
        <p>
          Trade records hold contract terms in Hedging.Application. The API validates these inputs,
          persists them in SQL Server, and dispatches swaps and options to their domain pricers.
          Pricing uses the selected curve snapshot; market rates and contract rates are separate
          inputs.
        </p>
      </Help>
      <dialog
        aria-labelledby="position-dialog-title"
        ref={dialog}
        onCancel={(e) => {
          if (busy) e.preventDefault();
          else setDraft(undefined);
        }}
      >
        <div className="dialog-heading">
          <div>
            <p className="eyebrow">CONTRACT TERMS</p>
            <h2 id="position-dialog-title">
              {draft && 'id' in draft ? 'Edit position' : 'Add position'}
            </h2>
          </div>
          <button
            className="icon-button"
            disabled={busy}
            aria-label="Close position editor"
            onClick={() => setDraft(undefined)}
          >
            <Icon name="close" />
          </button>
        </div>
        {draft && (
          <form onSubmit={save}>
            <fieldset disabled={busy}>
              <div className="fields">
                <label className="span-two">
                  Position name
                  <input
                    autoFocus
                    required
                    maxLength={200}
                    value={draft.name}
                    onChange={(e) => patch({ name: e.target.value })}
                  />
                </label>
                <label>
                  Instrument
                  <select value={draft.type} onChange={(e) => patch({ type: e.target.value })}>
                    <option value="swap">Swap</option>
                    <option value="capFloor">Cap / floor</option>
                  </select>
                </label>
                <label>
                  Notional (USD)
                  <input
                    type="number"
                    min="1"
                    step="any"
                    required
                    value={draft.notional}
                    onChange={(e) => patch({ notional: Number(e.target.value) })}
                  />
                </label>
                <label>
                  Start date
                  <input
                    type="date"
                    min="2025-01-02"
                    required
                    value={draft.startDate}
                    onChange={(e) => patch({ startDate: e.target.value })}
                  />
                </label>
                <label>
                  Maturity date
                  <input
                    type="date"
                    min={draft.startDate}
                    required
                    value={draft.maturityDate}
                    onChange={(e) => patch({ maturityDate: e.target.value })}
                  />
                </label>
                <label>
                  {draft.type === 'swap' ? 'Fixed rate' : 'Strike'} (%)
                  <input
                    type="number"
                    step="0.001"
                    required
                    value={(draft.type === 'swap' ? draft.fixedRate : draft.strike) * 100}
                    onChange={(e) =>
                      patch({
                        [draft.type === 'swap' ? 'fixedRate' : 'strike']:
                          Number(e.target.value) / 100,
                      })
                    }
                  />
                </label>
                {draft.type === 'swap' ? (
                  <label>
                    Direction
                    <select
                      value={draft.direction}
                      onChange={(e) => patch({ direction: e.target.value })}
                    >
                      <option value="payFixed">Pay fixed</option>
                      <option value="receiveFixed">Receive fixed</option>
                    </select>
                  </label>
                ) : (
                  <>
                    <label>
                      Option
                      <select
                        value={String(draft.isCap)}
                        onChange={(e) => patch({ isCap: e.target.value === 'true' })}
                      >
                        <option value="true">Cap</option>
                        <option value="false">Floor</option>
                      </select>
                    </label>
                    <label>
                      Normal volatility (bp)
                      <input
                        type="number"
                        min="0"
                        step="any"
                        required
                        value={draft.normalVolatility * 10000}
                        onChange={(e) =>
                          patch({ normalVolatility: Number(e.target.value) / 10000 })
                        }
                      />
                    </label>
                  </>
                )}
              </div>
            </fieldset>
            <ErrorMessage message={error} />
            <p className="muted small">
              Saving updates the demonstration portfolio. Use Explore to experiment without
              modifying a saved position.
            </p>
            <div className="actions">
              <button className="primary" disabled={busy}>
                {busy ? 'Saving...' : 'Save position'}
              </button>
              <button type="button" disabled={busy} onClick={() => setDraft(undefined)}>
                Cancel
              </button>
            </div>
          </form>
        )}
      </dialog>
      <dialog
        aria-labelledby="delete-dialog-title"
        ref={deleteDialog}
        onCancel={(e) => {
          if (busy) e.preventDefault();
          else setDeleting(undefined);
        }}
      >
        <h2 id="delete-dialog-title">Delete this position?</h2>
        <p>
          {deleting?.name} will be removed from the inventory and portfolio. This cannot be undone.
        </p>
        <ErrorMessage message={error} />
        <div className="actions">
          <button className="danger" disabled={busy} onClick={() => void remove()}>
            {busy ? 'Deleting...' : 'Delete position'}
          </button>
          <button disabled={busy} onClick={() => setDeleting(undefined)}>
            Keep position
          </button>
        </div>
      </dialog>
    </>
  );
}
