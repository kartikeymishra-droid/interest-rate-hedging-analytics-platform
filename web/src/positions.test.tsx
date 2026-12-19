import { describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import { Trades } from './Portfolio';
import { PORTFOLIO, type Risk, type Trade } from './model';
const risk: Risk = { npv: 0, dv01: 0, keyRates: [], trades: [] };
const trade: Trade = {
  id: 'position-1',
  name: 'Saved payer',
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
describe('position lifecycle', () => {
  it('validates and sends a named position with portfolio membership and decimal rates', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockResolvedValue({ ok: true, status: 201, json: async () => trade });
    vi.stubGlobal('fetch', fetch);
    const saved = vi.fn().mockResolvedValue(undefined);
    render(<Trades trades={[]} risk={risk} onSaved={saved} onExplore={vi.fn()} />);
    await user.click(screen.getByRole('button', { name: '+ Add position' }));
    const dialog = screen.getByRole('dialog', { name: 'Add position' });
    await user.type(within(dialog).getByLabelText('Position name'), 'New swap');
    const rate = within(dialog).getByLabelText('Fixed rate (%)');
    await user.clear(rate);
    await user.type(rate, '4.25');
    await user.click(within(dialog).getByRole('button', { name: 'Save position' }));
    await waitFor(() => expect(saved).toHaveBeenCalledOnce());
    expect(fetch.mock.calls[0][0]).toBe('/api/v1/trades');
    expect(fetch.mock.calls[0][1].method).toBe('POST');
    const body = JSON.parse(fetch.mock.calls[0][1].body);
    expect(body.portfolioId).toBe(PORTFOLIO);
    expect(body.fixedRate).toBe(0.0425);
    expect(body.name).toBe('New swap');
    await screen.findByText('Position saved. Portfolio values have been refreshed.');
  });
  it('requires a delete decision and keeps the position when canceled', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockResolvedValue({ ok: true, status: 204 });
    vi.stubGlobal('fetch', fetch);
    const saved = vi.fn().mockResolvedValue(undefined);
    render(<Trades trades={[trade]} risk={risk} onSaved={saved} onExplore={vi.fn()} />);
    await user.click(screen.getByRole('button', { name: 'Delete Saved payer' }));
    expect(fetch).not.toHaveBeenCalled();
    await user.click(screen.getByRole('button', { name: 'Keep position' }));
    expect(fetch).not.toHaveBeenCalled();
    await user.click(screen.getByRole('button', { name: 'Delete Saved payer' }));
    await user.click(screen.getByRole('button', { name: 'Delete position' }));
    await waitFor(() => expect(saved).toHaveBeenCalledOnce());
    expect(fetch.mock.calls[0][0]).toBe('/api/v1/trades/position-1');
    expect(fetch.mock.calls[0][1].method).toBe('DELETE');
  });
  it('retains the edit dialog and form inputs when the backend rejects a save', async () => {
    const user = userEvent.setup();
    vi.stubGlobal(
      'fetch',
      vi.fn().mockResolvedValue({
        ok: false,
        status: 400,
        json: async () => ({
          errors: { MaturityDate: ['Maturity must follow the start date.'] },
        }),
      })
    );
    const saved = vi.fn();
    render(<Trades trades={[trade]} risk={risk} onSaved={saved} onExplore={vi.fn()} />);
    await user.click(screen.getByRole('button', { name: 'Edit' }));
    await user.click(screen.getByRole('button', { name: 'Save position' }));
    expect((await screen.findByRole('alert')).textContent).toContain(
      'Maturity must follow the start date.'
    );
    expect(screen.getByRole('dialog', { name: 'Edit position' })).toBeTruthy();
    expect((screen.getByLabelText('Position name') as HTMLInputElement).value).toBe('Saved payer');
    expect(saved).not.toHaveBeenCalled();
  });
});
