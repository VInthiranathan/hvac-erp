import { offered } from './offered';

describe('offered', () => {
  const rows = [
    { code: 'Morning', active: true },
    { code: 'Evening', active: false },
    { code: 'Night' },
  ];

  it('offers active rows (and rows from before the flag) plus the ones the record already has', () => {
    expect(offered(rows).map((r) => r.code)).toEqual(['Morning', 'Night']);
    expect(offered(rows, 'Evening').map((r) => r.code)).toEqual(['Morning', 'Evening', 'Night']);
    expect(offered(rows, null, undefined).map((r) => r.code)).toEqual(['Morning', 'Night']);
  });
});
