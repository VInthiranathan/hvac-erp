import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { CreateTenantRequest, TenantSummary, UpdateTenantRequest } from '../models/admin.model';

/** The companies of the installation, for platform administrators. */
@Injectable({ providedIn: 'root' })
export class PlatformTenantsService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/platform/tenants`;

  /** Every company, suspended ones included. */
  getAll(): Observable<TenantSummary[]> {
    return this.http.get<TenantSummary[]>(this.baseUrl);
  }

  /** Creates a company with its first store, defaults and first Admin (409 when the name is taken). */
  create(request: CreateTenantRequest): Observable<TenantSummary> {
    return this.http.post<TenantSummary>(this.baseUrl, request);
  }

  /** Edits a company, or suspends / resumes it (400 for the company being worked in). */
  update(id: number, request: UpdateTenantRequest): Observable<TenantSummary> {
    return this.http.put<TenantSummary>(`${this.baseUrl}/${id}`, request);
  }
}
