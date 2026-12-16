/** States of an order sent to the main ERP. */
export type ErpExportStatus = 'Pending' | 'Sent' | 'Failed';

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
