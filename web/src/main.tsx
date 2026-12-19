import { StrictMode } from 'react';
import { createRoot } from 'react-dom/client';
import './style.css';

function App() {
  return (
    <main>
      <p className="eyebrow">INTEREST RATE HEDGING</p>
      <h1>Understand the risk.<br />Build the hedge.</h1>
      <p className="intro">SOFR curves, derivatives pricing, and portfolio risk in one workspace.</p>
      <section aria-label="Platform capabilities">
        <article><span>01 / MARKET DATA</span><h2>Curve analytics</h2><p>Bootstrap SOFR discount factors and explore zero and forward rates.</p></article>
        <article><span>02 / VALUATION</span><h2>Trade pricing</h2><p>Value swaps, caps, and floors with transparent pricing conventions.</p></article>
        <article><span>03 / EXPOSURE</span><h2>Portfolio risk</h2><p>Measure bucketed DV01, explore scenarios, and size hedges.</p></article>
      </section>
      <p className="status" data-cy="platform-status">Platform foundation · Analytics arrive in the following phases</p>
    </main>
  );
}

createRoot(document.getElementById('root')!).render(<StrictMode><App /></StrictMode>);
