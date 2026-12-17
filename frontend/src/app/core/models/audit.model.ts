import { PageQuery } from './paging.model';

/** What happened to a row: as the API's `AuditAction`. */
export const AUDIT_ACTIONS = ['Created', 'Updated', 'Deleted', 'Exported'] as const;
export type AuditAction = (typeof AUDIT_ACTIONS)[number];

/**
 * The kinds of row the audit trail follows, as the API names them, in the order the filter offers
 * them. Kept in step with the server's `AuditPolicy` by `AuditPolicyFrontendTests`; a kind missing
 * here would still show in the list, only not as a filter.
 */
export const AUDITED_ENTITY_TYPES = [
  // Customers and their records.
  'Client',
  'Quote',
  'Repair',
  'ScheduledInstallation',
  'FGasRecord',
  // Who may do what.
  'TenantMembership',
  'StoreAccess',
  'Store',
  'Installer',
  'Operator',
  // The company's settings.
  'TenantBranding',
  'TenantErpConnection',
  'PdfTemplate',
  // Catalogue and prices.
  'ProductPriceList',
  'PriceListDiscountTier',
  'Product',
  'ProductType',
  'ServiceItem',
  'ExtraType',
  'IncentiveScheme',
  'ClientSource',
] as const;
export type AuditedEntityType = (typeof AUDITED_ENTITY_TYPES)[number];

/** A JSON value as the change recorded it. */
export type AuditValue = string | number | boolean | null | AuditValue[] | { [key: string]: AuditValue };

/** One recorded field of a change. */
export interface AuditChange {
  /** The property, camelCase as in the API (`price`, `role`). */
  field: string;
  /** False for personal data, secrets and documents: only the fact of a change is kept. */
  recorded: boolean;
  /** The value before; null for a creation, an unrecorded field, or a value that was empty. */
  old: AuditValue | null;
  /** The value after; null for a deletion, an unrecorded field, or a value now empty. */
  new: AuditValue | null;
}

/** One entry of the audit trail. */
export interface AuditEntry {
  id: number;
  /** When the change was saved (UTC). */
  at: string;
  /** Who made it; null for work with no caller behind it (the ERP worker). */
  userId: string | null;
  /** Their e-mail at the time. */
  userName: string | null;
  entityType: string;
  /** The row's key; a composite key joins its parts with `:`. */
  entityId: string;
  action: AuditAction;
  changes: AuditChange[];
}

/**
 * The audit trail's request: `sort` `at` (newest first by default), `entityType` or `user`;
 * `search` matches the e-mail or the row's key. `from` / `to` are instants with their offset
 * (`to` exclusive), so a day is one local midnight to the next.
 */
export interface AuditListQuery extends PageQuery {
  entityType?: string;
  entityId?: string;
  userId?: string;
  action?: AuditAction;
  from?: string;
  to?: string;
}
