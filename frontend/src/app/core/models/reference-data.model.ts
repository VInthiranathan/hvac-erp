/**
 * The company's reference data its Admin keeps in-app (`/api/admin/installers`, `…/operators`,
 * `…/client-sources`). `inUse`: some record names the row, so it can be deactivated, not deleted.
 */
export interface ReferenceRow {
  id: number;
  active: boolean;
  inUse: boolean;
}

export interface InstallerAdmin extends ReferenceRow {
  name: string;
  mobile: string | null;
  email: string | null;
  department: string | null;
  /** 1–999; installers sharing a crew share a calendar lane. */
  crew: number | null;
}

export interface OperatorAdmin extends ReferenceRow {
  code: string;
  name: string;
  extension: number | null;
  email: string | null;
}

export interface ClientSourceAdmin extends ReferenceRow {
  description: string;
}

/** The URL segment of each list under `/api/admin`. */
export type ReferenceKind = 'installers' | 'operators' | 'client-sources';

/** The body of a create or edit: the row's own fields and `active`. */
export type ReferenceRequest = Record<string, string | number | boolean | null>;
