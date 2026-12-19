import { useState } from 'react';
const entries = [
  [
    'SOFR',
    'The Secured Overnight Financing Rate is an overnight USD borrowing benchmark. This project uses an illustrative quote strip to build a single discount and projection curve.',
  ],
  [
    'Basis point (bp)',
    'One basis point is 0.01 percentage points, or 0.0001 as a decimal rate. Moving from 4.00% to 4.25% is a +25 bp move.',
  ],
  [
    'Notional',
    'The reference amount used to calculate interest payments. Swaps here do not exchange this amount. A larger notional usually scales value and risk proportionally.',
  ],
  [
    'Net present value (NPV)',
    'The discounted value of future cash flows, accounting for the contract direction. A positive swap NPV is an asset to its holder; a negative value is a liability.',
  ],
  [
    'Discount factor',
    'The value today of one dollar received on a future date. For positive rates it is generally less than one. Negative rates can produce factors above one.',
  ],
  [
    'Zero rate',
    'The continuously compounded rate from the valuation date to one future date. The project reports zero rates on an ACT/365F basis.',
  ],
  [
    'Forward rate',
    'A rate implied between two future dates by the curve. Here it is [DF(start) / DF(end) − 1] divided by the ACT/360 accrual fraction.',
  ],
  [
    'Par rate',
    'The fixed swap rate that makes fixed and floating leg present values equal. A newly priced swap at that rate has approximately zero NPV.',
  ],
  [
    'DV01',
    'The value change for a small one-basis-point decline in market quotes. The implementation uses a central down/up bump and recalibrates the curve. The sign follows the position direction.',
  ],
  [
    'Key-rate DV01',
    'Sensitivity to one market quote bucket at a time. It locates the maturities driving exposure and is the vector used to fit hedges.',
  ],
  [
    'Normal volatility',
    'An absolute annualized rate volatility in the Bachelier model. 100 volatility basis points means 0.01 in decimal rate units. It is different from lognormal volatility.',
  ],
  [
    'Vega',
    'The change in option value for a small increase in volatility. This project reports vega per one basis point of normal volatility.',
  ],
  [
    'Cap & floor',
    'A cap is a collection of options that benefit when forward rates exceed the strike. A floor benefits when forward rates fall below the strike. The positions here are purchased options.',
  ],
  [
    'Accrual fraction',
    'The fraction of a year used to compute interest. ACT/360 divides actual days by 360; option expiry time and zero rates use ACT/365F here.',
  ],
  [
    'Modified following',
    'Move a nonbusiness date to the next business day, unless that crosses into another month, in which case move backward instead. The domain uses its US holiday calendar.',
  ],
  [
    'Calibration',
    'Solving curve discount factors so the chosen deposit, forward, and OIS instruments reproduce their input market quotes.',
  ],
  [
    'Residual risk',
    'The bucketed DV01 left after adding a proposed hedge. A smaller L2 norm means less exposure according to that measure, while individual buckets can still be material.',
  ],
  [
    'Snapshot & revision',
    'A dated set of market quotes. Saving quote changes increases its revision. Redis cache keys include the revision so pricing uses the correct calibrated version.',
  ],
];
export function Glossary() {
  const [query, setQuery] = useState('');
  const visible = entries.filter((e) => e.join(' ').toLowerCase().includes(query.toLowerCase()));
  return (
    <section>
      <div className="panel-heading">
        <div>
          <p className="eyebrow">THE LANGUAGE OF RATES</p>
          <h2>A working glossary</h2>
          <p className="muted">Definitions matched to this implementation.</p>
        </div>
        <label>
          Find a concept
          <input
            type="search"
            placeholder="Try DV01, basis point, or par..."
            value={query}
            onChange={(e) => setQuery(e.target.value)}
          />
        </label>
      </div>
      <div className="glossary-grid">
        {visible.map(([name, definition]) => (
          <article key={name}>
            <h3>{name}</h3>
            <p>{definition}</p>
          </article>
        ))}
      </div>
      {!visible.length && <p className="muted">No matching concept. Try a shorter search.</p>}
    </section>
  );
}
export function SourceCode({ source }: { source: string }) {
  const [copied, setCopied] = useState(false),
    [failed, setFailed] = useState(false);
  return (
    <>
      <div className="source-toolbar">
        <span>{source.split('\n').length} lines / C#</span>
        <button
          onClick={() =>
            void Promise.resolve()
              .then(() => navigator.clipboard.writeText(source))
              .then(() => {
                setCopied(true);
                setFailed(false);
              })
              .catch(() => setFailed(true))
          }
        >
          {copied ? 'Copied' : 'Copy source'}
        </button>
      </div>
      {failed && <p className="muted">Clipboard unavailable. Select the source text to copy it.</p>}
      <pre className="source-code">
        <code>
          {source.split('\n').map((line, i) => (
            <span className="code-line" key={i}>
              <span aria-hidden="true" className="line-number">
                {i + 1}
              </span>
              <span className={line.trim().startsWith('//') ? 'code-comment' : ''}>
                {line
                  .split(
                    /("[^"\n]*"|\b(?:public|private|static|sealed|class|record|return|var|new|if|else|foreach|double|int|throw|namespace|using|readonly|const|true|false|null)\b)/g
                  )
                  .map((token, j) => (
                    <span
                      key={j}
                      className={
                        /^"/.test(token)
                          ? 'code-string'
                          : /^(public|private|static|sealed|class|record|return|var|new|if|else|foreach|double|int|throw|namespace|using|readonly|const|true|false|null)$/.test(
                                token
                              )
                            ? 'code-keyword'
                            : undefined
                      }
                    >
                      {token}
                    </span>
                  ))}
              </span>
            </span>
          ))}
        </code>
      </pre>
    </>
  );
}
