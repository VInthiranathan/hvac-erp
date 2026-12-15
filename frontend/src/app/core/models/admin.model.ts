import { UserRole } from './branding.model';

/** The current company's identity, as its Admin edits it (`/api/admin/company`). */
export interface CompanyDetail {
  id: number;
  /** Shown in the company switcher; unique across companies. */
  name: string;
  legalName: string | null;
  vatNumber: string | null;
}

export interface UpdateCompanyRequest {
  name: string;
  legalName: string | null;
  vatNumber: string | null;
}

/** Column sizes of a company's identity, as the API enforces them. */
export const COMPANY_FIELD_LIMITS = { name: 150, legalName: 200, vatNumber: 30 } as const;

/** A store of the current company, as its Admin manages it (`/api/admin/stores`). */
export interface StoreDetail {
  id: number;
  name: string;
  address: string | null;
  city: string | null;
  phone: string | null;
  email: string | null;
  /** False hides the store from the switcher; its records stay. */
  isActive: boolean;
}

export interface UpsertStoreRequest {
  name: string;
  address?: string | null;
  city?: string | null;
  phone?: string | null;
  email?: string | null;
  isActive: boolean;
}

/** A member of the current company (`/api/admin/members`). */
export interface Member {
  id: number;
  userId: string;
  email: string;
  displayName: string;
  role: UserRole;
  /** True: every store, present and future. False: only `storeIds`. */
  allStores: boolean;
  storeIds: number[];
  installerId: number | null;
  /** False when a platform administrator has disabled the person everywhere. */
  isActive: boolean;
  /** The signed-in user's own membership. */
  isYou: boolean;
}

/** Adds someone by e-mail; a person with no account yet is invited and chooses a password. */
export interface AddMemberRequest {
  email: string;
  role: UserRole;
  allStores: boolean;
  storeIds?: number[];
  installerId?: number | null;
}

export interface UpdateMemberRequest {
  role: UserRole;
  allStores: boolean;
  storeIds?: number[];
  installerId?: number | null;
}

/** A company, as the platform administrator sees it (`/api/platform/tenants`). */
export interface TenantSummary {
  id: number;
  name: string;
  legalName: string | null;
  vatNumber: string | null;
  /** False while suspended: its members have no access, its data is kept. */
  isActive: boolean;
  createdAt: string;
  stores: number;
  members: number;
}

/** Creates a company with its first store, the defaults its quotes need and its first Admin. */
export interface CreateTenantRequest {
  name: string;
  legalName?: string | null;
  vatNumber?: string | null;
  firstStoreName: string;
  adminEmail: string;
}

export interface UpdateTenantRequest {
  name: string;
  legalName?: string | null;
  vatNumber?: string | null;
  isActive: boolean;
}

/** The roles a member can hold, in the order the UI offers them. */
export const USER_ROLES: readonly UserRole[] = ['Admin', 'Sales', 'Warehouse'];
