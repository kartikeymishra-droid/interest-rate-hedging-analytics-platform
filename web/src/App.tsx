import { Suspense, lazy, useEffect, useRef, useState } from 'react';
import { api, SNAPSHOT, PORTFOLIO, type Curve, type Risk, type Trade } from './model';
import { Icon, ErrorMessage } from './ui';
import { Overview, Trades } from './Portfolio';
import { Curves } from './Curves';
import { Scenarios, Hedges } from './Scenarios';
import { Glossary } from './Glossary';
const PricingLab = lazy(() => import('./Learning').then((m) => ({ default: m.PricingLab })));
const Mechanics = lazy(() => import('./Learning').then((m) => ({ default: m.Mechanics })));
const pages = [
  { name: 'Overview', icon: 'overview', hint: 'Your portfolio at a glance', group: 'WORKSPACE' },
  { name: 'Curves', icon: 'curve', hint: 'Market inputs & calibration' },
  { name: 'Trades', icon: 'trades', hint: 'Saved portfolio positions' },
  { name: 'Pricing lab', icon: 'lab', hint: 'Explore contract mechanics', group: 'EXPERIMENTS' },
  { name: 'Scenarios', icon: 'scenario', hint: 'Shock the market curve' },
  { name: 'Hedges', icon: 'hedge', hint: 'Offset bucket exposure' },
  { name: 'How it works', icon: 'learn', hint: 'Models, formulas & source', group: 'LEARN' },
];
const subtitles: Record<string, string> = {
  Overview: 'A connected view of market data, value, and exposure.',
  Curves: 'From market quotes to the value of a future dollar.',
  Trades: 'Your saved contracts, with room to explore each one.',
  'Pricing lab': 'Change an input. Trace the price. Understand the result.',
  Scenarios: 'Move the market and see where the portfolio responds.',
  Hedges: 'Choose instruments and understand the risk left behind.',
  'How it works': 'Follow the path from your inputs to the C# implementation.',
};
function route() {
  try {
    const name = decodeURIComponent(location.hash.slice(1));
    return pages.some((p) => p.name === name) ? name : 'Overview';
  } catch {
    return 'Overview';
  }
}
function readTheme() {
  try {
    return localStorage.getItem('rates-theme') === 'light' ? 'light' : 'dark';
  } catch {
    return 'dark';
  }
}
export default function App() {
  const [tab, setTab] = useState(route),
    [mobileOpen, setMobileOpen] = useState(false),
    [compactNav, setCompactNav] = useState(
      () => window.matchMedia?.('(max-width: 760px)')?.matches ?? false
    ),
    [theme, setTheme] = useState(readTheme),
    [interpolation, setInterpolation] = useState('logLinearDiscount'),
    [data, setData] = useState<{ curve: Curve; risk: Risk; trades: Trade[] }>(),
    [loading, setLoading] = useState(true),
    [error, setError] = useState(''),
    [updated, setUpdated] = useState(''),
    [seed, setSeed] = useState<Trade>(),
    [learning, setLearning] = useState(true);
  const generation = useRef(0);
  useEffect(() => {
    const media = window.matchMedia('(max-width: 760px)');
    const update = () => setCompactNav(media.matches);
    const escape = (event: KeyboardEvent) => {
      if (event.key === 'Escape') setMobileOpen(false);
    };
    media.addEventListener('change', update);
    window.addEventListener('keydown', escape);
    return () => {
      media.removeEventListener('change', update);
      window.removeEventListener('keydown', escape);
    };
  }, []);
  function navigate(name: string) {
    setTab(name);
    location.hash = encodeURIComponent(name);
    setMobileOpen(false);
    window.scrollTo({ top: 0, behavior: 'instant' });
  }
  useEffect(() => {
    const handler = () => {
      setTab(route());
      setMobileOpen(false);
    };
    window.addEventListener('hashchange', handler);
    return () => window.removeEventListener('hashchange', handler);
  }, []);
  useEffect(() => {
    document.documentElement.dataset.theme = theme;
    try {
      localStorage.setItem('rates-theme', theme);
    } catch {}
  }, [theme]);
  useEffect(() => {
    document.title = `${tab} · SOFR Studio`;
  }, [tab]);
  async function refresh(signal?: AbortSignal) {
    const current = ++generation.current;
    setLoading(true);
    setError('');
    try {
      const [curve, risk, trades] = await Promise.all([
        api<Curve>(`curves/${SNAPSHOT}?interpolation=${interpolation}`, 'GET', undefined, signal),
        api<Risk>(
          `portfolios/${PORTFOLIO}/risk?snapshotId=${SNAPSHOT}&interpolation=${interpolation}`,
          'GET',
          undefined,
          signal
        ),
        api<Trade[]>('trades', 'GET', undefined, signal),
      ]);
      if (current === generation.current) {
        setData({ curve, risk, trades });
        setUpdated(new Date().toLocaleTimeString([], { hour: '2-digit', minute: '2-digit' }));
      }
    } catch (e) {
      if (current === generation.current && !signal?.aborted)
        setError(e instanceof Error ? e.message : String(e));
    } finally {
      if (current === generation.current && !signal?.aborted) setLoading(false);
    }
  }
  useEffect(() => {
    const controller = new AbortController();
    void refresh(controller.signal);
    return () => controller.abort();
  }, [interpolation]);
  const marketKey = interpolation + ':' + (data?.curve.revision ?? 0);
  function explore(trade: Trade) {
    try {
      sessionStorage.removeItem('sofr-lab-' + trade.id);
    } catch {}
    setSeed(trade);
    navigate('Pricing lab');
  }
  return (
    <div className="app-shell">
      <a
        className="skip-link"
        href="#workspace-content"
        onClick={(event) => {
          event.preventDefault();
          document.getElementById('workspace-content')?.focus();
        }}
      >
        Skip to content
      </a>
      <aside
        inert={compactNav && !mobileOpen}
        className={'sidebar ' + (mobileOpen ? 'is-open' : '')}
      >
        <a
          className="brand"
          href="#Overview"
          onClick={(e) => {
            e.preventDefault();
            navigate('Overview');
          }}
        >
          <span className="brand-mark">
            <Icon name="curve" size={25} />
          </span>
          <span>
            SOFR <b>Studio</b>
            <small>INTEREST RATE WORKBENCH</small>
          </span>
        </a>
        <nav aria-label="Workspace navigation">
          {pages.map((page) => (
            <div key={page.name}>
              {page.group && <p className="nav-group">{page.group}</p>}
              <button
                aria-current={tab === page.name ? 'page' : undefined}
                onClick={() => navigate(page.name)}
              >
                <Icon name={page.icon} />
                <span>
                  {page.name}
                  <small>{page.hint}</small>
                </span>
                {tab === page.name && <span className="nav-dot" />}
              </button>
            </div>
          ))}
        </nav>
        <div className="sidebar-bottom">
          <span className="badge">
            <i className="status-dot" /> LOCAL WORKSPACE
          </span>
          <p>
            Illustrative USD rates
            <br />
            Valuation date: 02 Jan 2025
          </p>
          <button className="quiet" onClick={() => setTheme(theme === 'dark' ? 'light' : 'dark')}>
            <Icon name="sun" size={17} /> {theme === 'dark' ? 'Switch to light' : 'Switch to dark'}
          </button>
        </div>
      </aside>
      {mobileOpen && (
        <button
          aria-label="Close navigation"
          className="sidebar-backdrop"
          onClick={() => setMobileOpen(false)}
        />
      )}
      <div className="workspace">
        <div className="topbar">
          <div className="breadcrumb">
            <button
              className="mobile-menu icon-button"
              aria-label="Toggle navigation"
              aria-expanded={mobileOpen}
              onClick={() => setMobileOpen(!mobileOpen)}
            >
              <Icon name="menu" />
            </button>
            <span>USD Rates</span>
            <span className="muted">/</span>
            <strong>{tab}</strong>
          </div>
          <div className="topbar-actions">
            <span className={'connection ' + (error ? 'offline' : '')}>
              <i className="status-dot" />
              {loading ? 'Refreshing' : error ? 'Connection issue' : 'API connected'}
            </span>
            <button
              className="icon-button"
              disabled={loading}
              aria-label="Refresh market and portfolio"
              onClick={() => void refresh()}
            >
              <Icon name="refresh" />
            </button>
          </div>
        </div>
        <main id="workspace-content" tabIndex={-1}>
          <header className="page-heading">
            <div>
              <p className="eyebrow">
                {tab === 'Pricing lab' ? 'INTERACTIVE ANALYTICS' : 'USD / SOFR WORKSPACE'}
              </p>
              <h1>{tab}</h1>
              <p>{subtitles[tab]}</p>
            </div>
            <div className="page-controls">
              <label className="compact-label">
                Curve interpolation
                <select
                  disabled={loading}
                  value={interpolation}
                  onChange={(e) => setInterpolation(e.target.value)}
                >
                  <option value="logLinearDiscount">Log-linear discount</option>
                  <option value="linearZero">Linear zero rates</option>
                </select>
              </label>
              {!['Overview', 'How it works'].includes(tab) && (
                <label className="toggle">
                  <input
                    type="checkbox"
                    checked={learning}
                    onChange={(e) => setLearning(e.target.checked)}
                  />{' '}
                  Show explanations
                </label>
              )}
            </div>
          </header>
          <div className="context-strip">
            <span>
              <i className="status-dot" /> Demonstration portfolio
            </span>
            <span>USD</span>
            <span>02 Jan 2025</span>
            <span>Revision {data?.curve.revision ?? '—'}</span>
            <span className="context-updated">
              {updated ? `Refreshed ${updated}` : 'Connecting to local API'}
            </span>
          </div>
          {error && (
            <>
              <ErrorMessage message={error} />
              <div className="hint">
                <strong>Unable to refresh the workspace.</strong> Check that the local API, SQL
                Server, and Redis containers are running.{' '}
                {data ? 'Previously loaded data is retained; retry before using analytics.' : ''}
                <button onClick={() => void refresh()}>Retry connection</button>
              </div>
            </>
          )}
          {loading && (
            <div role="status" className="loading-bar">
              <span />
              Loading curve and revaluing portfolio...
            </div>
          )}
          {!data ? (
            <div className="loading-grid" aria-label="Loading workspace">
              <div className="skeleton tall" />
              <div className="skeleton tall" />
            </div>
          ) : (
            <div
              className={learning || tab === 'How it works' ? 'learning-on' : 'learning-off'}
              aria-busy={loading}
            >
              <fieldset className="workspace-fieldset" disabled={loading || Boolean(error)}>
                <Suspense fallback={<div className="skeleton tall" />}>
                  {tab === 'Overview' && (
                    <Overview
                      curve={data.curve}
                      risk={data.risk}
                      trades={data.trades.filter((trade) =>
                        data.risk.trades.some((value) => value.id === trade.id)
                      )}
                      navigate={navigate}
                    />
                  )}
                  {tab === 'Curves' && (
                    <Curves
                      key={marketKey}
                      curve={data.curve}
                      interpolation={interpolation}
                      onSaved={() => refresh()}
                    />
                  )}
                  {tab === 'Trades' && (
                    <Trades
                      trades={data.trades}
                      risk={data.risk}
                      onSaved={() => refresh()}
                      onExplore={explore}
                    />
                  )}
                  {tab === 'Pricing lab' && (
                    <PricingLab
                      key={marketKey + (seed?.id ?? 'scratch')}
                      snapshotId={SNAPSHOT}
                      interpolation={interpolation}
                      initialTrade={seed}
                    />
                  )}
                  {tab === 'Scenarios' && (
                    <Scenarios
                      key={marketKey + data.risk.npv}
                      curve={data.curve}
                      risk={data.risk}
                      interpolation={interpolation}
                    />
                  )}
                  {tab === 'Hedges' && (
                    <Hedges
                      key={marketKey + data.risk.npv}
                      curve={data.curve}
                      risk={data.risk}
                      interpolation={interpolation}
                    />
                  )}
                  {tab === 'How it works' && (
                    <>
                      <section className="learning-banner">
                        <p className="eyebrow">THE MODEL MAP</p>
                        <h2>One curve. A connected chain of calculations.</h2>
                        <p>
                          Start with market quotes, solve discount factors, value future payments,
                          then rebuild and reprice to measure risk. Explore the source and suggested
                          experiments for each step below.
                        </p>
                        <div className="chips">
                          <span>React + TypeScript</span>
                          <span>ASP.NET Core API</span>
                          <span>Pure C# domain</span>
                          <span>SQL + Redis</span>
                        </div>
                      </section>
                      <Mechanics />
                      <Glossary />
                    </>
                  )}
                </Suspense>
              </fieldset>
            </div>
          )}
          <footer>
            <span>SOFR Studio / local learning workspace</span>
            <span>Illustrative quotes · single-curve pricing · no live execution</span>
          </footer>
        </main>
      </div>
    </div>
  );
}
