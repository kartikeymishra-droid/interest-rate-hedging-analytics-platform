import { describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { PricingLab } from './Learning';
import { Curves } from './Curves';
import { Scenarios, Hedges } from './Scenarios';
import { Trades } from './Portfolio';
import { Glossary } from './Glossary';
import { SNAPSHOT, type Curve, type Risk, type Trade } from './model';
const curve: Curve = {
  snapshotId: SNAPSHOT,
  name: 'Example',
  valuationDate: '2025-01-02',
  revision: 1,
  inputs: [
    { instrument: 'oisSwap', tenorMonths: 12, rate: 0.04 },
    { instrument: 'oisSwap', tenorMonths: 120, rate: 0.041 },
  ],
  pillars: [],
  points: [
    { date: '2026-01-02', tenorYears: 1, zeroRate: 0.04, forwardRate: 0.04, discountFactor: 0.96 },
    {
      date: '2035-01-02',
      tenorYears: 10,
      zeroRate: 0.041,
      forwardRate: 0.041,
      discountFactor: 0.67,
    },
  ],
};
const risk: Risk = {
  npv: 100,
  dv01: 12,
  keyRates: [
    { tenorMonths: 12, dv01: 4 },
    { tenorMonths: 120, dv01: 8 },
  ],
  trades: [],
};
const trade: Trade = {
  id: 'position-1',
  name: 'Five year payer',
  type: 'swap',
  notional: 5000000,
  startDate: '2025-04-02',
  maturityDate: '2030-01-02',
  fixedRate: 0.04,
  strike: 0.04,
  direction: 'payFixed',
  isCap: true,
  normalVolatility: 0.01,
};
const ok = (body: unknown) => ({ ok: true, status: 200, json: async () => body });
describe('learning workflows', () => {
  it('prices a saved trade as an unsaved experiment and applies the reported par rate', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockResolvedValue(
      ok({
        npv: 100,
        parRate: 0.039,
        fixedLegPv: 900,
        floatingLegPv: 1000,
        dv01: -42,
        keyRates: [],
      })
    );
    vi.stubGlobal('fetch', fetch);
    render(<PricingLab snapshotId={SNAPSHOT} interpolation="linearZero" initialTrade={trade} />);
    await user.click(screen.getByRole('button', { name: 'Price experiment' }));
    await screen.findByText('Fair fixed rate');
    const [url, options] = fetch.mock.calls[0];
    const body = JSON.parse(options.body);
    expect(url).toBe('/api/v1/pricing/swap');
    expect(body.trade.notional).toBe(5000000);
    expect(body.trade.fixedRate).toBe(0.04);
    expect(body.interpolation).toBe('linearZero');
    expect(body.snapshotId).toBe(SNAPSHOT);
    await user.click(screen.getByRole('button', { name: 'Set contract to par rate' }));
    expect((screen.getByLabelText('Fixed rate (%)') as HTMLInputElement).value).toBe('3.9');
    expect(screen.queryByText('Fair fixed rate')).toBeNull();
    expect(fetch).toHaveBeenCalledTimes(1);
  });
  it('retains scratch inputs when navigating away and returning', async () => {
    const user = userEvent.setup();
    const view = render(<PricingLab snapshotId={SNAPSHOT} interpolation="logLinearDiscount" />);
    const input = screen.getByLabelText('Notional (USD)');
    await user.clear(input);
    await user.type(input, '2500000');
    view.unmount();
    render(<PricingLab snapshotId={SNAPSHOT} interpolation="logLinearDiscount" />);
    expect((screen.getByLabelText('Notional (USD)') as HTMLInputElement).value).toBe('2500000');
  });
  it('previews a curve before allowing a save and clears stale preview after editing', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockResolvedValue(ok({ ...curve, revision: 0 }));
    vi.stubGlobal('fetch', fetch);
    const saved = vi.fn().mockResolvedValue(undefined);
    render(<Curves curve={curve} interpolation="logLinearDiscount" onSaved={saved} />);
    expect(
      (screen.getByRole('button', { name: 'Save to portfolio' }) as HTMLButtonElement).disabled
    ).toBe(true);
    const quote = screen.getByLabelText('1Y quote percent');
    await user.clear(quote);
    await user.type(quote, '4.5');
    await user.click(screen.getByRole('button', { name: 'Preview calibration' }));
    await waitFor(() =>
      expect(
        (screen.getByRole('button', { name: 'Save to portfolio' }) as HTMLButtonElement).disabled
      ).toBe(false)
    );
    expect(fetch.mock.calls[0][0]).toBe('/api/v1/curves/preview');
    expect(saved).not.toHaveBeenCalled();
    await user.clear(quote);
    await user.type(quote, '4.6');
    expect(
      (screen.getByRole('button', { name: 'Save to portfolio' }) as HTMLButtonElement).disabled
    ).toBe(true);
    await user.click(screen.getByRole('button', { name: 'Preview calibration' }));
    await waitFor(() =>
      expect(
        (screen.getByRole('button', { name: 'Save to portfolio' }) as HTMLButtonElement).disabled
      ).toBe(false)
    );
    await user.click(screen.getByRole('button', { name: 'Save to portfolio' }));
    await waitFor(() => expect(saved).toHaveBeenCalledOnce());
    expect(fetch.mock.calls[2][0]).toBe('/api/v1/curves/build');
  });
  it('keeps an invalid curve draft unsaved and shows the backend validation message', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockResolvedValue({
      ok: false,
      status: 400,
      json: async () => ({ errors: { Inputs: ['Quotes must have increasing tenors.'] } }),
    });
    vi.stubGlobal('fetch', fetch);
    render(<Curves curve={curve} interpolation="linearZero" onSaved={vi.fn()} />);
    await user.click(screen.getByRole('button', { name: 'Apply to draft' }));
    await user.click(screen.getByRole('button', { name: 'Preview calibration' }));
    expect((await screen.findByRole('alert')).textContent).toContain(
      'Quotes must have increasing tenors.'
    );
    expect(
      (screen.getByRole('button', { name: 'Save to portfolio' }) as HTMLButtonElement).disabled
    ).toBe(true);
  });
  it('sends custom shocks in pillar order and clears results when inputs change', async () => {
    const user = userEvent.setup();
    const fetch = vi
      .fn()
      .mockResolvedValue(ok({ baseNpv: 100, shockedNpv: 90, pnl: -10, trades: [] }));
    vi.stubGlobal('fetch', fetch);
    render(<Scenarios curve={curve} risk={risk} interpolation="linearZero" />);
    await user.selectOptions(screen.getByLabelText('Curve shock'), 'custom');
    const first = screen.getByLabelText('1Y shock (bp)');
    await user.clear(first);
    await user.type(first, '25');
    await user.click(screen.getByRole('button', { name: 'Run scenario' }));
    await screen.findByText('Scenario P&L');
    expect(JSON.parse(fetch.mock.calls[0][1].body).customBasisPoints).toEqual([25, 0]);
    await user.clear(first);
    expect(screen.queryByText('Scenario P&L')).toBeNull();
  });
  it('disables an empty hedge selection and submits the chosen tenor set', async () => {
    const user = userEvent.setup();
    const fetch = vi
      .fn()
      .mockResolvedValue(
        ok({ initialNorm: 100, residualNorm: 20, residualRisk: risk.keyRates, hedges: [] })
      );
    vi.stubGlobal('fetch', fetch);
    render(<Hedges curve={curve} risk={risk} interpolation="logLinearDiscount" />);
    await user.click(screen.getByRole('button', { name: 'Clear selection' }));
    expect(
      (screen.getByRole('button', { name: 'Calculate 0-instrument hedge' }) as HTMLButtonElement)
        .disabled
    ).toBe(true);
    await user.click(screen.getByRole('button', { name: 'One swap / 5Y' }));
    await user.click(screen.getByRole('button', { name: 'Calculate 1-instrument hedge' }));
    await screen.findByText('80.0%');
    expect(JSON.parse(fetch.mock.calls[0][1].body).tenorMonths).toEqual([60]);
  });
  it('filters positions and sends the exact selected trade to the pricing lab', async () => {
    const user = userEvent.setup();
    const explore = vi.fn();
    render(
      <Trades
        trades={[
          trade,
          { ...trade, id: 'floor', name: 'Floor position', type: 'capFloor', isCap: false },
        ]}
        risk={risk}
        onSaved={vi.fn()}
        onExplore={explore}
      />
    );
    await user.selectOptions(screen.getByLabelText('Contract'), 'Pay fixed');
    expect(screen.queryByText('Floor position')).toBeNull();
    await user.click(screen.getByRole('button', { name: 'Explore' }));
    expect(explore).toHaveBeenCalledWith(trade);
  });
  it('finds a concept by its meaning in the glossary', async () => {
    const user = userEvent.setup();
    render(<Glossary />);
    await user.type(screen.getByLabelText('Find a concept'), 'reference amount');
    expect(screen.getByRole('heading', { name: 'Notional' })).toBeTruthy();
    expect(screen.queryByRole('heading', { name: 'SOFR' })).toBeNull();
  });
});
