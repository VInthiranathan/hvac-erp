import { QuoteStatus } from './quote.model';
import { RepairStatus, RepairType } from './repair.model';

/** One kind of record in a global search: the first matches and whether there are more (`SearchGroupDto`). */
export interface SearchGroup<T> {
  items: T[];
  hasMore: boolean;
}

/** A client found by name, code, phone, mobile or tax code. `phone` is the mobile, else the landline. */
export interface SearchClientHit {
  id: number;
  fullName: string;
  code: string;
  city: string | null;
  phone: string | null;
}

/** A quote found by its number (`12`, `12/1` or `12/1.2`). */
export interface SearchQuoteHit {
  id: number;
  number: number;
  version: number;
  revision: number;
  clientName: string;
  status: QuoteStatus;
  createdAt: string;
}

/** A repair or revision found by its number or its description. */
export interface SearchRepairHit {
  id: number;
  type: RepairType;
  status: RepairStatus;
  clientName: string;
  description: string;
  insertedAt: string;
}

/** What `GET /api/search` found (`GlobalSearchDto`). */
export interface GlobalSearchResult {
  clients: SearchGroup<SearchClientHit>;
  quotes: SearchGroup<SearchQuoteHit>;
  repairs: SearchGroup<SearchRepairHit>;
}
