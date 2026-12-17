import { offered } from './offered';

describe('offered', () => {
  const rows = [
    { id: 1, active: true },
    { id: 2, active: false },
    { id: 3, active: false },
  ];

  it('offers the active rows only when nothing is kept', () => {
    expect(offered(rows, null).map((r) => r.id)).toEqual([1]);
    expect(offered(rows, undefined).map((r) => r.id)).toEqual([1]);
  });

  it('keeps a deactivated row the record already names, in list order', () => {
    expect(offered(rows, 3).map((r) => r.id)).toEqual([1, 3]);
    expect(offered(rows, [3, 2]).map((r) => r.id)).toEqual([1, 2, 3]);
  });
});
