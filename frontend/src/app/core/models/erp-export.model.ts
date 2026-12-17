/** States of an order sent to the main ERP. */
export type ErpExportStatus = 'Pending' | 'Sent' | 'Failed';

/** Where a sent order stands in the ERP, in ERP-neutral terms (backend `ErpOrderStates`). */
export type ErpOrderState = 'Open' | 'InProgress' | 'Fulfilled' | 'Invoiced' | 'Cancelled';

/** Status-chip variant per ERP order state. */
const ERP_ORDER_STATE_CHIP: Record<ErpOrderState, string> = {
  Open: 'new',
  InProgress: 'in-progress',
  Fulfilled: 'ready',
  Invoiced: 'closed',
  Cancelled: 'on-hold',
};

/** Classes of the status chip for an ERP order state. */
export function erpOrderStateChipClass(state: ErpOrderState): string {
  return `status-chip status-chip--${ERP_ORDER_STATE_CHIP[state]}`;
}

/** True once the order is invoiced or cancelled: the ERP is no longer asked about it. */
export function isFinalErpOrderState(state: ErpOrderState | null | undefined): boolean {
  return state === 'Invoiced' || state === 'Cancelled';
}

/** One export in the admin list (`GET /api/erp-exports`). */
export interface ErpExportListItem {
  quoteId: number;
  quoteNumber: string;
  clientName: string;
  status: ErpExportStatus;
  /** Pushes tried since it was queued, or last put back in the queue. */
  attempts: number;
  erpOrderNumber: string | null;
  lastError: string | null;
  createdAt: string;
  sentAt: string | null;
  /** When the worker tries again (pending only); null means on its next run. */
  nextAttemptAt: string | null;
  /** Where the order stands in the ERP, once read back. */
  erpState: ErpOrderState | null;
  /** The ERP's invoice number, once invoiced. */
  invoiceNumber: string | null;
}

/** `GET /api/erp-exports` — mirrors the API's ErpExportListDto. */
export interface ErpExportList {
  /** False while no ERP connection is configured: nothing is queued or sent. */
  enabled: boolean;
  failed: number;
  pending: number;
  sent: number;
  /** The requested state's exports (or all), most recently queued first. */
  items: ErpExportListItem[];
  /** More exports match than the list carries. */
  truncated: boolean;
}

/** The field limits the API enforces on a company's ERP connection. */
export const ERP_CONNECTION_LIMITS = { baseUrl: 500, apiKeyHeader: 100, apiKey: 500 } as const;

/**
 * `GET /api/admin/erp-connection` — mirrors the API's ErpConnectionDto. The API key itself never
 * comes back: `hasApiKey` says one is stored, `apiKeyUnreadable` that the server can no longer
 * decrypt it (the encryption key changed), `canStoreApiKey` that the server can store one at all.
 */
export interface ErpConnection {
  /** False while the company has no connection: the other values are the defaults. */
  configured: boolean;
  enabled: boolean;
  provider: string;
  baseUrl: string | null;
  apiKeyHeader: string;
  hasApiKey: boolean;
  apiKeyUnreadable: boolean;
  canStoreApiKey: boolean;
  updatedAt: string | null;
  updatedBy: string | null;
}

/**
 * `PUT /api/admin/erp-connection`. A blank `apiKey` keeps the stored one; `removeApiKey` drops it.
 * A blank `apiKeyHeader` means `X-Api-Key`.
 */
export interface UpdateErpConnectionRequest {
  enabled: boolean;
  baseUrl: string;
  apiKeyHeader: string | null;
  apiKey: string | null;
  removeApiKey: boolean;
}

/** One of the outcomes `POST /api/admin/erp-connection/test` reports. */
export type ErpConnectionOutcome =
  | 'ok'
  | 'notConfigured'
  | 'keyUnreadable'
  | 'unreachable'
  | 'keyRefused'
  | 'notFound'
  | 'erpError'
  | 'notSupported';

/** `POST /api/admin/erp-connection/test` — mirrors the API's ErpConnectionTestDto. */
export interface ErpConnectionTest {
  success: boolean;
  outcome: ErpConnectionOutcome;
  /** The API's own wording (English), shown as a detail line. */
  message: string;
  statusCode: number | null;
  elapsedMs: number;
}
