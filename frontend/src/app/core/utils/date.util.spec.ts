import { fromLocalDateIso, localDayStart, toLocalDateIso, toLocalDateTimeIso } from './date.util';

describe('toLocalDateTimeIso', () => {
  it('serializes the local calendar date at midnight, with no offset', () => {
    expect(toLocalDateTimeIso(new Date(2026, 2, 7))).toBe('2026-03-07T00:00:00');
  });

  it('ignores the time of day and keeps the local date even when UTC is a different day', () => {
    // 00:30 local is still the 1st locally, whatever the runner's UTC offset — toISOString() would not be.
    expect(toLocalDateTimeIso(new Date(2026, 0, 1, 0, 30))).toBe('2026-01-01T00:00:00');
    expect(toLocalDateTimeIso(new Date(2026, 11, 31, 23, 59))).toBe('2026-12-31T00:00:00');
  });

  it('zero-pads month and day', () => {
    expect(toLocalDateTimeIso(new Date(2027, 8, 4))).toBe('2027-09-04T00:00:00');
  });
});

describe('toLocalDateIso / fromLocalDateIso', () => {
  it('round-trips a local calendar day without a UTC shift', () => {
    expect(toLocalDateIso(new Date(2026, 0, 1, 0, 30))).toBe('2026-01-01');
    expect(fromLocalDateIso('2026-12-31')).toEqual(new Date(2026, 11, 31));
  });

  it('reads nothing from an absent or malformed day', () => {
    expect(fromLocalDateIso(null)).toBeNull();
    expect(fromLocalDateIso('31/12/2026')).toBeNull();
  });
});

describe('localDayStart', () => {
  it('writes the local midnight of a day with its offset, the same instant as the local Date', () => {
    const start = localDayStart('2026-12-17')!;
    expect(start).toMatch(/^2026-12-17T00:00:00[+-]\d{2}:\d{2}$/);
    expect(new Date(start).getTime()).toBe(new Date(2026, 11, 17).getTime());
  });

  it('moves by whole local days, across a month and a year', () => {
    expect(localDayStart('2026-12-31', 1)).toMatch(/^2027-01-01T00:00:00/);
    expect(new Date(localDayStart('2026-12-31', 1)!).getTime()).toBe(new Date(2027, 0, 1).getTime());
  });

  it('reads nothing from an absent or malformed day', () => {
    expect(localDayStart(undefined)).toBeNull();
    expect(localDayStart('17/12/2026', 1)).toBeNull();
  });
});
