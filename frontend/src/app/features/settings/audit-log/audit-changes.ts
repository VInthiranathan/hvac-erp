import { AuditChange } from '../../../core/models/audit.model';

/** The longest value shown in a change summary; the API already cuts text at 500 characters. */
const MAX_VALUE = 60;

/** `ApiKeyHeader` → `Api key header`: a readable name for a property the API reports by its code name. */
export function propertyLabel(name: string): string {
  const words = name
    .replace(/([a-z0-9])([A-Z])/g, '$1 $2')
    .replace(/([A-Z])([A-Z][a-z])/g, '$1 $2')
    .toLowerCase();
  return words.charAt(0).toUpperCase() + words.slice(1);
}

/** A value as one short line: `—` for none, text cut with an ellipsis. */
export function formatValue(value: unknown): string {
  if (value === null || value === undefined || value === '') return '—';
  const text = typeof value === 'string' ? value : JSON.stringify(value);
  return text.length > MAX_VALUE ? `${text.slice(0, MAX_VALUE - 1)}…` : text;
}

/** One property's change as a line: `Price: 50 → 65`, `Price: 65` (created), `Price: 50` (deleted). */
export function describeChange(name: string, change: AuditChange, changedText: string): string {
  const label = propertyLabel(name);
  if (change.changed) return `${label}: ${changedText}`;
  const hasOld = 'old' in change;
  const hasNew = 'new' in change;
  if (hasOld && hasNew) return `${label}: ${formatValue(change.old)} → ${formatValue(change.new)}`;
  return `${label}: ${formatValue(hasNew ? change.new : change.old)}`;
}

/** Every change of an entry, one line each, in the order the API wrote them. */
export function describeChanges(
  changes: Record<string, AuditChange>,
  changedText: string,
): string[] {
  return Object.entries(changes).map(([name, change]) => describeChange(name, change, changedText));
}
