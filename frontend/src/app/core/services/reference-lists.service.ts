import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { PagedResult, PageQuery, pageParams } from '../models/paging.model';
import { ReferenceEntry } from '../models/lookup.model';

/** The company's own reference lists an Admin keeps (`/api/admin/<list>`). */
export type ReferenceListKind = 'installers' | 'operators' | 'clientSources';

const PATHS: Record<ReferenceListKind, string> = {
  installers: 'installers',
  operators: 'operators',
  clientSources: 'client-sources',
};

/** A page request of a reference list: `active` keeps only active (true) or retired (false) entries. */
export interface ReferenceListQuery extends PageQuery {
  active?: boolean;
}

/**
 * Installers, operators and client sources, for the company's Admin. An entry a record names cannot be
 * deleted (409): it is retired instead (`active` false), and pickers stop offering it.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceListsService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/admin`;

  list<T extends ReferenceEntry>(
    kind: ReferenceListKind,
    query: ReferenceListQuery = {},
  ): Observable<PagedResult<T>> {
    return this.http.get<PagedResult<T>>(this.url(kind), { params: pageParams(query) });
  }

  create<T extends ReferenceEntry>(kind: ReferenceListKind, body: object): Observable<T> {
    return this.http.post<T>(this.url(kind), body);
  }

  update<T extends ReferenceEntry>(
    kind: ReferenceListKind,
    id: number,
    body: object,
  ): Observable<T> {
    return this.http.put<T>(`${this.url(kind)}/${id}`, body);
  }

  delete(kind: ReferenceListKind, id: number): Observable<void> {
    return this.http.delete<void>(`${this.url(kind)}/${id}`);
  }

  private url(kind: ReferenceListKind): string {
    return `${this.baseUrl}/${PATHS[kind]}`;
  }
}
