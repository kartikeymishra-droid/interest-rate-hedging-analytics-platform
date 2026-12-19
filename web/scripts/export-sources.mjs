import { readFileSync, writeFileSync } from 'node:fs';
import { fileURLToPath } from 'node:url';
import { basename, join } from 'node:path';
const root = fileURLToPath(new URL('../../', import.meta.url));
const files = [
  'src/Hedging.Domain/Curves/CurveBootstrapper.cs',
  'src/Hedging.Domain/Curves/DiscountCurve.cs',
  'src/Hedging.Domain/Dates/Schedule.cs',
  'src/Hedging.Domain/Pricing/SwapPricer.cs',
  'src/Hedging.Domain/Pricing/CapFloorPricer.cs',
  'src/Hedging.Domain/Pricing/Bachelier.cs',
  'src/Hedging.Domain/Risk/RateRiskCalculator.cs',
  'src/Hedging.Domain/Risk/ScenarioEngine.cs',
  'src/Hedging.Domain/Risk/HedgeOptimizer.cs',
  'src/Hedging.Application/CurveService.cs',
];
const sources = Object.fromEntries(
  files.map((file) => [
    basename(file),
    readFileSync(join(root, file), 'utf8').replace(/\r\n/g, '\n'),
  ])
);
const destination = join(root, 'web/src/sources.json');
if (process.argv.includes('--check')) {
  const actual = JSON.parse(readFileSync(destination, 'utf8').replace(/^\uFEFF/, ''));
  const stale = Object.keys(sources).filter((key) => sources[key] !== actual[key]);
  if (stale.length || Object.keys(actual).length !== files.length) {
    console.error('Source snapshots are stale. Run npm run sources:export. ' + stale.join(', '));
    process.exitCode = 1;
  } else console.log('Source snapshots match the implementation.');
} else {
  writeFileSync(destination, JSON.stringify(sources, null, 2) + '\n');
  console.log('Exported ' + files.length + ' source snapshots.');
}
