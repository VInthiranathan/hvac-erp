import { joinDetails } from '../../../core/layout/compact-layout';
import {
  ClientSourceAdmin,
  InstallerAdmin,
  OperatorAdmin,
  ReferenceKind,
  ReferenceRow,
} from '../../../core/models/reference-data.model';

/** Which list a settings route shows; also its translation key under `admin.referenceData`. */
export type ReferenceListKey = 'installers' | 'operators' | 'clientSources';

/** One field of the add / edit dialog; its label is `admin.referenceData.fields.<key>`. */
export interface ReferenceField {
  /** The property on the row and in the request. */
  key: string;
  type: 'text' | 'email' | 'tel' | 'number';
  required?: boolean;
  maxLength?: number;
  min?: number;
  max?: number;
  /** Takes the dialog's full width. */
  wide?: boolean;
}

/** Translates a key with parameters (Transloco's `translate`). */
export type Translate = (key: string, params?: Record<string, unknown>) => string;

/** What differs between the lists: the API segment, the fields, and how a row reads in the table. */
export interface ReferenceList<T extends ReferenceRow = ReferenceRow> {
  key: ReferenceListKey;
  kind: ReferenceKind;
  fields: readonly ReferenceField[];
  /** The row's name in the table and in messages. */
  primary(row: T): string;
  /** The small second line: crew, contact, code. */
  details(row: T, t: Translate): string;
}

function define<T extends ReferenceRow>(list: ReferenceList<T>): ReferenceList {
  return list as unknown as ReferenceList;
}

/** The highest crew number the API accepts. */
export const MAX_CREW = 999;

export const REFERENCE_LISTS: Record<ReferenceListKey, ReferenceList> = {
  installers: define<InstallerAdmin>({
    key: 'installers',
    kind: 'installers',
    fields: [
      { key: 'name', type: 'text', required: true, maxLength: 100, wide: true },
      { key: 'crew', type: 'number', min: 1, max: MAX_CREW },
      { key: 'department', type: 'text', maxLength: 100 },
      { key: 'mobile', type: 'tel', maxLength: 30 },
      { key: 'email', type: 'email', maxLength: 150 },
    ],
    primary: (row) => row.name,
    details: (row, t) =>
      joinDetails(
        row.crew != null ? t('admin.referenceData.crewLabel', { crew: row.crew }) : t('admin.referenceData.noCrew'),
        row.mobile || row.email,
        row.department,
      ),
  }),
  operators: define<OperatorAdmin>({
    key: 'operators',
    kind: 'operators',
    fields: [
      { key: 'name', type: 'text', required: true, maxLength: 100, wide: true },
      { key: 'code', type: 'text', required: true, maxLength: 50 },
      { key: 'extension', type: 'number', min: 0 },
      { key: 'email', type: 'email', maxLength: 150, wide: true },
    ],
    primary: (row) => row.name,
    details: (row, t) =>
      joinDetails(
        row.code,
        row.extension != null ? t('admin.referenceData.extensionLabel', { extension: row.extension }) : null,
        row.email,
      ),
  }),
  clientSources: define<ClientSourceAdmin>({
    key: 'clientSources',
    kind: 'client-sources',
    fields: [{ key: 'description', type: 'text', required: true, maxLength: 150, wide: true }],
    primary: (row) => row.description,
    details: () => '',
  }),
};
