import { formatNumber } from '@angular/common';
import {
  ClientSource,
  ExtraType,
  Installer,
  Operator,
  ServiceItem,
} from '../../../core/models/lookup.model';
import { PriceListAdmin, ProductTypeAdmin } from '../../../core/models/catalogue.model';
import { ListEntry, ReferenceListKind } from '../../../core/services/reference-lists.service';
import { joinDetails } from '../../../core/layout/compact-layout';
import { DataTableColumn, DataTableSummary } from '../../../shared/data-table/data-table.model';

/** An amount as the `number: '1.2-2'` pipe of the tables writes it (the app's default locale), in euro. */
export const amount = (value: number) => `${formatNumber(value, 'en-US', '1.2-2')} €`;

/** Where a select field's options come from. */
export type ReferenceOptions = 'productTypes';

/**
 * One field of an entry's form; its label is `referenceLists.fields.<key>`. `tiers` is a list of
 * percentages (a discount ladder).
 */
export interface ReferenceField {
  key: string;
  type: 'text' | 'email' | 'int' | 'decimal' | 'bool' | 'select' | 'tiers';
  required?: boolean;
  maxLength?: number;
  min?: number;
  max?: number;
  /** Text the value must match (codes). */
  pattern?: RegExp;
  /** Set when the entry is added, read-only after (codes). */
  fixedOnEdit?: boolean;
  /** Sent in capitals. */
  upper?: boolean;
  /** The value of a new entry. */
  initial?: string | number | boolean | null;
  /** Shown after the value: `%` or `€`. */
  suffix?: '%' | '€';
  /** The options of a `select`. */
  options?: ReferenceOptions;
  /** Takes the whole row of the form. */
  wide?: boolean;
}

/** What one list shows and edits. Texts are under `referenceLists.<kind>`. */
export interface ReferenceListConfig<T extends ListEntry = ListEntry> {
  kind: ReferenceListKind;
  /** The default order (`field` or `field:desc`). */
  sort: string;
  columns: DataTableColumn<T>[];
  /** Columns shown as amounts (`1.234,50 €`). */
  amounts?: string[];
  summary: DataTableSummary<T>;
  fields: ReferenceField[];
  /** Whether entries are retired (`active`) rather than only deleted: a status filter, column and toggle. */
  retire: boolean;
  /** The entry's name in messages and the delete prompt. */
  name: (entry: T) => string;
  /**
   * Why an entry can be neither retired nor deleted, as a key under `referenceLists`; null when it can.
   */
  locked?: (entry: T) => string | null;
}

/** Limits the API enforces (`ReferenceListService`). */
export const MAX_CREW = 99;

const STATUS: DataTableColumn<ListEntry> = {
  key: 'active',
  header: 'admin.status',
  exportValue: (e, t) => t(e.active ? 'admin.active' : 'referenceLists.retired'),
};
const STATUS_COMPACT: DataTableColumn<ListEntry> = {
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
  retire: true,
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
  retire: true,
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
  retire: true,
  name: (s) => s.description,
};

const PRODUCT_TYPES: ReferenceListConfig<ProductTypeAdmin> = {
  kind: 'productTypes',
  sort: 'name',
  columns: [
    { key: 'name', header: 'referenceLists.fields.name', sort: 'name', value: (t) => t.name },
    {
      key: 'description',
      header: 'referenceLists.fields.description',
      value: (t) => t.description,
    },
    {
      key: 'serviceItems',
      header: 'referenceLists.fields.serviceItemCount',
      value: (t) => t.serviceItems,
      align: 'end',
    },
  ],
  summary: {
    header: 'referenceLists.fields.name',
    sort: 'name',
    primary: (t) => t.name,
    secondary: (t) => t.description,
  },
  fields: [
    { key: 'name', type: 'text', required: true, maxLength: 100, wide: true },
    { key: 'description', type: 'text', maxLength: 500, wide: true },
  ],
  retire: false,
  name: (t) => t.name,
};

const SERVICE_ITEMS: ReferenceListConfig<ServiceItem> = {
  kind: 'serviceItems',
  sort: 'name',
  columns: [
    { key: 'name', header: 'referenceLists.fields.name', sort: 'name', value: (s) => s.name },
    { key: 'code', header: 'referenceLists.fields.code', sort: 'code', value: (s) => s.code },
    {
      key: 'price',
      header: 'referenceLists.fields.price',
      sort: 'price',
      align: 'end',
      exportValue: (s) => s.price,
    },
    STATUS,
    STATUS_COMPACT,
  ],
  amounts: ['price'],
  summary: {
    header: 'referenceLists.fields.name',
    sort: 'name',
    primary: (s) => s.name,
    secondary: (s) => joinDetails(s.code, amount(s.price)),
  },
  fields: [
    { key: 'name', type: 'text', required: true, maxLength: 150, wide: true },
    { key: 'price', type: 'decimal', required: true, min: 0, suffix: '€', initial: 0 },
    { key: 'productTypeId', type: 'select', options: 'productTypes' },
    { key: 'description', type: 'text', maxLength: 500, wide: true },
  ],
  retire: true,
  name: (s) => s.name,
  // The quote pricing reads these rows by code (`InstallationCostItems`).
  locked: (s) => (s.code ? 'engineRow' : null),
};

const CODE = /^[A-Za-z0-9_]+$/;

const EXTRA_TYPES: ReferenceListConfig<ExtraType> = {
  kind: 'extraTypes',
  sort: 'sortOrder',
  columns: [
    {
      key: 'sortOrder',
      header: 'referenceLists.fields.sortOrder',
      sort: 'sortOrder',
      value: (e) => e.sortOrder,
      align: 'end',
    },
    { key: 'label', header: 'referenceLists.fields.label', sort: 'label', value: (e) => e.label },
    { key: 'code', header: 'referenceLists.fields.code', sort: 'code', value: (e) => e.code },
    {
      key: 'defaultPrice',
      header: 'referenceLists.fields.defaultPrice',
      sort: 'defaultPrice',
      exportValue: (e) => e.defaultPrice,
      align: 'end',
    },
    STATUS,
    STATUS_COMPACT,
  ],
  amounts: ['defaultPrice'],
  summary: {
    header: 'referenceLists.fields.label',
    sort: 'label',
    primary: (e) => e.label,
    secondary: (e) => joinDetails(e.code, amount(e.defaultPrice)),
  },
  fields: [
    {
      key: 'code',
      type: 'text',
      required: true,
      maxLength: 50,
      pattern: CODE,
      fixedOnEdit: true,
      upper: true,
    },
    { key: 'label', type: 'text', required: true, maxLength: 150 },
    { key: 'defaultPrice', type: 'decimal', required: true, min: 0, suffix: '€', initial: 0 },
    { key: 'sortOrder', type: 'int', required: true, min: 0, initial: 0 },
    { key: 'quantityBased', type: 'bool', initial: false },
    { key: 'excludedFromVat', type: 'bool', initial: false },
    { key: 'description', type: 'text', maxLength: 500, wide: true },
  ],
  retire: true,
  name: (e) => e.label,
};

const percent = (value: number) => `${value}%`;

const PRICE_LISTS: ReferenceListConfig<PriceListAdmin> = {
  kind: 'priceLists',
  sort: 'description',
  columns: [
    {
      key: 'description',
      header: 'referenceLists.fields.description',
      sort: 'description',
      value: (p) => p.description,
    },
    { key: 'vat', header: 'referenceLists.fields.vat', value: (p) => percent(p.vat), align: 'end' },
    {
      key: 'markup',
      header: 'referenceLists.fields.markup',
      value: (p) => percent(p.markup),
      align: 'end',
    },
    {
      key: 'discountTiers',
      header: 'referenceLists.fields.discountTiers',
      value: (p) => p.discountTiers.map(percent).join(' + '),
    },
    {
      key: 'products',
      header: 'referenceLists.fields.productCount',
      value: (p) => p.products,
      align: 'end',
    },
  ],
  summary: {
    header: 'referenceLists.fields.description',
    sort: 'description',
    primary: (p) => p.description,
    secondary: (p) => joinDetails(percent(p.vat), p.discountTiers.map(percent).join(' + ')),
  },
  fields: [
    { key: 'description', type: 'text', required: true, maxLength: 200, wide: true },
    { key: 'vat', type: 'decimal', required: true, min: 0, max: 100, suffix: '%', initial: 22 },
    { key: 'markup', type: 'decimal', required: true, min: 0, suffix: '%', initial: 0 },
    {
      key: 'initialDiscount',
      type: 'decimal',
      required: true,
      min: 0,
      max: 100,
      suffix: '%',
      initial: 0,
    },
    { key: 'transportFee', type: 'decimal', required: true, min: 0, suffix: '€', initial: 0 },
    { key: 'wasteDisposalFee', type: 'decimal', required: true, min: 0, suffix: '€', initial: 0 },
    { key: 'depositFee', type: 'decimal', required: true, min: 0, suffix: '€', initial: 0 },
    { key: 'coversExternalCode', type: 'bool', initial: false },
    { key: 'discountTiers', type: 'tiers', min: 0, max: 100, wide: true },
  ],
  retire: false,
  name: (p) => p.description,
};

/** The most rungs a discount ladder takes (`CatalogueService.MaxDiscountTiers`). */
export const MAX_DISCOUNT_TIERS = 10;

export const REFERENCE_LISTS: Record<ReferenceListKind, ReferenceListConfig> = {
  installers: INSTALLERS as unknown as ReferenceListConfig,
  operators: OPERATORS as unknown as ReferenceListConfig,
  clientSources: CLIENT_SOURCES as unknown as ReferenceListConfig,
  productTypes: PRODUCT_TYPES as unknown as ReferenceListConfig,
  serviceItems: SERVICE_ITEMS as unknown as ReferenceListConfig,
  extraTypes: EXTRA_TYPES as unknown as ReferenceListConfig,
  priceLists: PRICE_LISTS as unknown as ReferenceListConfig,
};

type BodyValue = string | number | boolean | number[] | null;

const isBlank = (raw: unknown) => raw === null || raw === undefined || raw === '';

/**
 * The request body of a form's values: text trimmed (empty → null, codes in capitals), numbers as
 * numbers (empty → null), flags as flags, a ladder as its percentages in order, and `active` for a
 * list whose entries are retired.
 */
export function referenceBody(
  config: Pick<ReferenceListConfig, 'fields' | 'retire'>,
  values: Record<string, unknown>,
): Record<string, BodyValue> {
  const body: Record<string, BodyValue> = {};
  if (config.retire) {
    body['active'] = values['active'] !== false;
  }
  for (const field of config.fields) {
    const raw = values[field.key];
    switch (field.type) {
      case 'int':
      case 'decimal':
      case 'select':
        body[field.key] = isBlank(raw) ? null : Number(raw);
        break;
      case 'bool':
        body[field.key] = raw === true;
        break;
      case 'tiers':
        body[field.key] = ((raw as unknown[] | null) ?? []).filter((v) => !isBlank(v)).map(Number);
        break;
      default: {
        const text = typeof raw === 'string' ? raw.trim() : '';
        body[field.key] = text === '' ? null : field.upper ? text.toUpperCase() : text;
      }
    }
  }
  return body;
}
