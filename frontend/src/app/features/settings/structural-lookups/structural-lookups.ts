/** One structural lookup: its name in the API's routes and the translations of its codes. */
export interface StructuralLookupKind {
  /** As the API names it: `/api/platform/lookups/<kind>`. */
  kind: string;
  /** Its texts: `structuralLookups.kinds.<key>`. */
  key: string;
  /** The translation key the app shows a code with, wherever it shows one. */
  shownAs: (code: string) => string;
}

/** The key under `quotes.statuses` of a quote status (as `quoteStatusKey` of the quotes list). */
const QUOTE_STATUS_KEYS: Record<string, string> = {
  Draft: 'draft',
  SurveyDone: 'surveyed',
  Recalled: 'recalled',
  Confirmed: 'confirmed',
};

/** The lookups every company shares, in the order the screen offers them. */
export const STRUCTURAL_LOOKUPS: readonly StructuralLookupKind[] = [
  { kind: 'repair-statuses', key: 'repairStatuses', shownAs: (c) => `repairs.statuses.${c}` },
  {
    kind: 'quote-statuses',
    key: 'quoteStatuses',
    shownAs: (c) => `quotes.statuses.${QUOTE_STATUS_KEYS[c] ?? c}`,
  },
  { kind: 'vat-options', key: 'vatOptions', shownAs: (c) => `quotes.vatOptions.${c}` },
  { kind: 'day-slots', key: 'daySlots', shownAs: (c) => `installations.slots.${c}` },
  { kind: 'quote-departments', key: 'quoteDepartments', shownAs: (c) => `quotes.departments.${c}` },
  {
    kind: 'duct-system-types',
    key: 'ductSystemTypes',
    shownAs: (c) => `quotes.ductSystemTypes.${c}`,
  },
];

/** Limits the API enforces (`StructuralLookupService`). */
export const STRUCTURAL_LOOKUP_LIMITS = { label: 100, description: 500, maxSortOrder: 9999 };

/** A colour as the API takes it: `#RRGGBB`. */
export const HEX_COLOR = /^#[0-9a-fA-F]{6}$/;
