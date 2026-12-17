import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpContext } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { EVERY_STORE } from '../interceptors/tenant.interceptor';
import { ReferenceKind, ReferenceRequest, ReferenceRow } from '../models/reference-data.model';

/**
 * Installers, operators and client sources, as the company's Admin edits them. Every call is made
 * without the selected store (`EVERY_STORE`): whether an operator is in use, and whether one may be
 * deleted, depends on the quotes of every store.
 */
@Injectable({ providedIn: 'root' })
export class ReferenceDataService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/admin`;
  private context = () => new HttpContext().set(EVERY_STORE, true);

  /** Every row, inactive ones included. */
  list<T extends ReferenceRow>(kind: ReferenceKind): Observable<T[]> {
    return this.http.get<T[]>(`${this.baseUrl}/${kind}`, { context: this.context() });
  }

  /** Adds a row (409 when its code or description is taken). */
  create<T extends ReferenceRow>(kind: ReferenceKind, request: ReferenceRequest): Observable<T> {
    return this.http.post<T>(`${this.baseUrl}/${kind}`, request, { context: this.context() });
  }

  /** Edits a row, `active` included. */
  update<T extends ReferenceRow>(kind: ReferenceKind, id: number, request: ReferenceRequest): Observable<T> {
    return this.http.put<T>(`${this.baseUrl}/${kind}/${id}`, request, { context: this.context() });
  }

  /** Deletes a row no record names (409 otherwise). */
  delete(kind: ReferenceKind, id: number): Observable<void> {
    return this.http.delete<void>(`${this.baseUrl}/${kind}/${id}`, { context: this.context() });
  }
}
