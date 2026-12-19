import { afterEach, beforeEach, vi } from 'vitest';
import { cleanup } from '@testing-library/react';
beforeEach(() => {
  sessionStorage.clear();
  localStorage.clear();
});
afterEach(() => {
  cleanup();
  vi.unstubAllGlobals();
});
vi.mock('recharts', async () => {
  const React = await import('react');
  return Object.fromEntries(
    [
      'ResponsiveContainer',
      'LineChart',
      'Line',
      'XAxis',
      'YAxis',
      'Tooltip',
      'CartesianGrid',
      'Legend',
      'BarChart',
      'Bar',
      'ReferenceLine',
    ].map((name) => [
      name,
      ({ children }: { children?: import('react').ReactNode }) =>
        React.createElement('div', { 'data-chart': name }, children),
    ])
  );
});
Object.defineProperty(HTMLDialogElement.prototype, 'showModal', {
  configurable: true,
  value: function (this: HTMLDialogElement) {
    this.open = true;
  },
});
Object.defineProperty(HTMLDialogElement.prototype, 'close', {
  configurable: true,
  value: function (this: HTMLDialogElement) {
    this.open = false;
  },
});
beforeEach(() => {
  Object.defineProperty(window, 'matchMedia', {
    configurable: true,
    value: vi.fn().mockImplementation((query) => ({
      matches: false,
      media: query,
      addEventListener: vi.fn(),
      removeEventListener: vi.fn(),
    })),
  });
  vi.stubGlobal('scrollTo', vi.fn());
  window.history.replaceState(null, '', '/');
});
