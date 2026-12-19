import { describe, expect, it, vi } from 'vitest';
import { render, screen, waitFor, within } from '@testing-library/react';
import userEvent from '@testing-library/user-event';
import App from './App';
const curve = {
  snapshotId: 'snapshot',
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
  ],
};
function connect() {
  const fetch = vi.fn().mockImplementation(async (url: string) => ({
    ok: true,
    status: 200,
    json: async () =>
      url.includes('/curves/')
        ? curve
        : url.includes('/risk')
          ? { npv: 100, dv01: 12, keyRates: [{ tenorMonths: 12, dv01: 12 }], trades: [] }
          : [],
  }));
  vi.stubGlobal('fetch', fetch);
  return fetch;
}
describe('workspace shell', () => {
  it('preserves lab input across navigation and keeps the content skip link on the current page', async () => {
    const user = userEvent.setup();
    connect();
    render(<App />);
    await screen.findByText('Your RATES WORKBENCH'.toUpperCase());
    const navigation = screen.getByRole('navigation', { name: 'Workspace navigation' });
    await user.click(within(navigation).getByRole('button', { name: /Pricing lab/ }));
    await screen.findByText('Your experiment');
    const input = screen.getByLabelText('Notional (USD)');
    await user.clear(input);
    await user.type(input, '3500000');
    await user.click(screen.getByRole('link', { name: 'Skip to content' }));
    expect(screen.getByRole('heading', { name: 'Pricing lab', level: 1 })).toBeTruthy();
    expect(document.activeElement?.id).toBe('workspace-content');
    await user.click(within(navigation).getByRole('button', { name: /Trades/ }));
    await screen.findByRole('heading', { name: 'Positions' });
    await user.click(within(navigation).getByRole('button', { name: /Pricing lab/ }));
    await screen.findByText('Your experiment');
    expect((screen.getByLabelText('Notional (USD)') as HTMLInputElement).value).toBe('3500000');
  });
  it('switches theme and refreshes all analytics using the selected interpolation', async () => {
    const user = userEvent.setup();
    const fetch = connect();
    render(<App />);
    await screen.findByText('YOUR RATES WORKBENCH');
    await user.click(screen.getByRole('button', { name: 'Switch to light' }));
    expect(document.documentElement.dataset.theme).toBe('light');
    expect(localStorage.getItem('rates-theme')).toBe('light');
    await user.selectOptions(screen.getByLabelText('Curve interpolation'), 'linearZero');
    await waitFor(() =>
      expect(
        fetch.mock.calls.filter(([url]) => String(url).includes('interpolation=linearZero'))
      ).toHaveLength(2)
    );
    await screen.findByText('YOUR RATES WORKBENCH');
  });
  it('shows a retry state for an unavailable API and recovers when it returns', async () => {
    const user = userEvent.setup();
    const fetch = vi.fn().mockRejectedValue(new Error('API unavailable'));
    vi.stubGlobal('fetch', fetch);
    render(<App />);
    expect((await screen.findByRole('alert')).textContent).toContain('API unavailable');
    fetch.mockImplementation(async (url: string) => ({
      ok: true,
      status: 200,
      json: async () =>
        url.includes('/curves/')
          ? curve
          : url.includes('/risk')
            ? { npv: 0, dv01: 0, keyRates: [], trades: [] }
            : [],
    }));
    await user.click(screen.getByRole('button', { name: 'Retry connection' }));
    await screen.findByText('YOUR RATES WORKBENCH');
    expect(screen.queryByRole('alert')).toBeNull();
  });
});
