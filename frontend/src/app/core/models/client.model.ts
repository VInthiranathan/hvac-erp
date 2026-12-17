import { PageQuery } from './paging.model';

export interface Client {
  id: number;
  code: string;
  fullName: string;
  address?: string;
  city?: string;
  phone?: string;
  mobile?: string;
  email?: string;
  taxCode?: string;
  shippingAddress?: string;
  shippingCity?: string;
  sourceId?: number;
  sourceDescription?: string;
  referredByClientId?: number;
}

export interface UpsertClientRequest {
  code: string;
  fullName: string;
  address?: string;
  city?: string;
  phone?: string;
  mobile?: string;
  email?: string;
  taxCode?: string;
  shippingAddress?: string;
  shippingCity?: string;
  sourceId?: number;
  referredByClientId?: number;
}

/** A page of the client registry: `search` matches name, code, phone or mobile; sortable by `fullName`, `code`, `city`, `source`. */
export interface ClientListQuery extends PageQuery {
  sourceId?: number;
  city?: string;
}

/**
 * Everything held about one client, for a data-access request (`GET /api/clients/{id}/export`):
 * their registry entry and every quote, ERP order, repair, installation and F-Gas record naming
 * them. Saved as a file as it comes; the SPA reads only what names the file.
 */
export interface ClientDataExport {
  exportedAt: string;
  exportedBy: string | null;
  client: Client;
  referredByClientCode: string | null;
  quotes: unknown[];
  erpOrders: unknown[];
  repairs: unknown[];
  installations: unknown[];
  fGasRecords: unknown[];
}
