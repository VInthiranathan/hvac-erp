/**
 * Serializes a `Date` picked from a date-only control (e.g. a Material datepicker) using its
 * local calendar date, not `Date.prototype.toISOString()` — which converts to UTC and silently
 * shifts the date backward by a day for any positive UTC offset (e.g. CEST, UTC+2: a local
 * midnight becomes 22:00 the previous day), corrupting date-only values the server treats as
 * plain calendar dates (e.g. rejecting a same-day booking as "in the past").
 */
export function toLocalDateTimeIso(date: Date): string {
  return `${toLocalDateIso(date)}T00:00:00`;
}

/** The local calendar day of a `Date` as `yyyy-MM-dd` (a date-only query value), never shifted to UTC. */
export function toLocalDateIso(date: Date): string {
  const year = date.getFullYear();
  const month = String(date.getMonth() + 1).padStart(2, '0');
  const day = String(date.getDate()).padStart(2, '0');
  return `${year}-${month}-${day}`;
}

/** Local midnight of a `yyyy-MM-dd` day, for a datepicker; null when absent or malformed. */
export function fromLocalDateIso(value: string | null | undefined): Date | null {
  const match = /^(\d{4})-(\d{2})-(\d{2})$/.exec(value ?? '');
  return match ? new Date(Number(match[1]), Number(match[2]) - 1, Number(match[3])) : null;
}

/**
 * The instant a local calendar day (`yyyy-MM-dd`) starts, `days` later, written with the offset in
 * force at that midnight: `2026-12-17T00:00:00+01:00`. For filters on instants (the audit trail's
 * `from` / `to`), where the day the user picked means their own midnights; a day across a
 * daylight-saving change still runs from one local midnight to the next. Null when absent or malformed.
 */
export function localDayStart(day: string | null | undefined, days = 0): string | null {
  const date = fromLocalDateIso(day);
  if (!date) {
    return null;
  }
  date.setDate(date.getDate() + days);
  const minutes = -date.getTimezoneOffset();
  const abs = Math.abs(minutes);
  const offset = `${minutes < 0 ? '-' : '+'}${String(Math.floor(abs / 60)).padStart(2, '0')}:${String(abs % 60).padStart(2, '0')}`;
  return `${toLocalDateIso(date)}T00:00:00${offset}`;
}
