import {
  ClientSource,
  Installer,
  Operator,
  ReferenceEntry,
} from '../../../core/models/lookup.model';
import { ReferenceListKind } from '../../../core/services/reference-lists.service';
import { joinDetails } from '../../../core/layout/compact-layout';
import { DataTableColumn, DataTableSummary } from '../../../shared/data-table/data-table.model';

/** One field of a reference entry's form; `label` is a key under `referenceLists.fields`. */
export interface ReferenceField {
  key: string;
  type: 'text' | 'email' | 'int';
  required?: boolean;
  maxLength?: number;
  min?: number;
  max?: number;
  /** Takes the whole row of the form. */
  wide?: boolean;
}

/** What one reference list shows and edits. Texts are under `referenceLists.<kind>`. */
export interface ReferenceListConfig<T extends ReferenceEntry = ReferenceEntry> {
  kind: ReferenceListKind;
  /** The default order (`field` or `field:desc`). */
  sort: string;
  columns: DataTableColumn<T>[];
  summary: DataTableSummary<T>;
  fields: ReferenceField[];
  /** The entry's name in messages and the delete prompt. */
  name: (entry: T) => string;
}

/** Limits the API enforces (`ReferenceListService`). */
export const MAX_CREW = 99;

const STATUS: DataTableColumn<ReferenceEntry> = { key: 'active', header: 'admin.status' };
const STATUS_COMPACT: DataTableColumn<ReferenceEntry> = {
  key: 'activeCompact',
  header: 'admin.status',
  layout: 'compact',
  align: 'end',
};

const INSTALLERS: ReferenceListConfig<Installer> = {
  kind: 'installers',
  sort: 'name',
  columns: [
    { key: 'name', header: 'referenceLists.fields.name', sort: 'name', value: (i) => i.name },
    {
      key: 'crew',
      header: 'referenceLists.fields.crew',
      sort: 'crew',
      value: (i) => i.crew,
      align: 'end',
    },
    {
      key: 'department',
      header: 'referenceLists.fields.department',
      sort: 'department',
      value: (i) => i.department,
    },
    { key: 'mobile', header: 'referenceLists.fields.mobile', value: (i) => i.mobile },
    { key: 'email', header: 'referenceLists.fields.email', value: (i) => i.email },
    STATUS,
    STATUS_COMPACT,
  ],
  summary: {
    header: 'referenceLists.fields.name',
    sort: 'name',
    primary: (i) => i.name,
    secondary: (i) => joinDetails(i.crew ? `#${i.crew}` : null, i.department, i.mobile),
  },
  fields: [
    { key: 'name', type: 'text', required: true, maxLength: 100, wide: true },
    { key: 'crew', type: 'int', min: 1, max: MAX_CREW },
    { key: 'department', type: 'text', maxLength: 100 },
    { key: 'mobile', type: 'text', maxLength: 30 },
    { key: 'email', type: 'email', maxLength: 150 },
  ],
  name: (i) => i.name,
};

const OPERATORS: ReferenceListConfig<Operator> = {
  kind: 'operators',
  sort: 'name',
  columns: [
    { key: 'code', header: 'referenceLists.fields.code', sort: 'code', value: (o) => o.code },
    { key: 'name', header: 'referenceLists.fields.name', sort: 'name', value: (o) => o.name },
    {
      key: 'extension',
      header: 'referenceLists.fields.extension',
      value: (o) => o.extension,
      align: 'end',
    },
    { key: 'email', header: 'referenceLists.fields.email', value: (o) => o.email },
    STATUS,
    STATUS_COMPACT,
  ],
  summary: {
    header: 'referenceLists.fields.name',
    sort: 'name',
    primary: (o) => o.name,
    secondary: (o) => joinDetails(o.code, o.email),
  },
  fields: [
    { key: 'code', type: 'text', required: true, maxLength: 50 },
    { key: 'name', type: 'text', required: true, maxLength: 100 },
    { key: 'extension', type: 'int', min: 0 },
    { key: 'email', type: 'email', maxLength: 150 },
  ],
  name: (o) => o.name,
};

const CLIENT_SOURCES: ReferenceListConfig<ClientSource> = {
  kind: 'clientSources',
  sort: 'description',
  columns: [
    {
      key: 'description',
      header: 'referenceLists.fields.description',
      sort: 'description',
      value: (s) => s.description,
    },
    STATUS,
    STATUS_COMPACT,
  ],
  summary: {
    header: 'referenceLists.fields.description',
    sort: 'description',
    primary: (s) => s.description,
  },
  fields: [{ key: 'description', type: 'text', required: true, maxLength: 150, wide: true }],
  name: (s) => s.description,
};

export const REFERENCE_LISTS: Record<ReferenceListKind, ReferenceListConfig> = {
  installers: INSTALLERS as unknown as ReferenceListConfig,
  operators: OPERATORS as unknown as ReferenceListConfig,
  clientSources: CLIENT_SOURCES as unknown as ReferenceListConfig,
};

/**
 * The request body of a form's values: text trimmed (empty → null), numbers as numbers (empty → null),
 * and `active`.
 */
export function referenceBody(
  fields: readonly ReferenceField[],
  values: Record<string, unknown>,
): Record<string, string | number | boolean | null> {
  const body: Record<string, string | number | boolean | null> = {
    active: values['active'] !== false,
  };
  for (const field of fields) {
    const raw = values[field.key];
    if (field.type === 'int') {
      body[field.key] = raw === null || raw === undefined || raw === '' ? null : Number(raw);
    } else {
      const text = typeof raw === 'string' ? raw.trim() : '';
      body[field.key] = text === '' ? null : text;
    }
  }
  return body;
}
