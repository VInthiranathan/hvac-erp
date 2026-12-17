import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuditEntry, AuditLogQuery } from '../models/audit.model';
import { PagedResult, pageParams } from '../models/paging.model';

/** The current company's audit log, for its Admin. Read-only: the API writes it with each change. */
@Injectable({ providedIn: 'root' })
export class AuditLogService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/audit-entries`;

  /** One page of the log, newest first unless sorted otherwise. */
  list(query: AuditLogQuery = {}): Observable<PagedResult<AuditEntry>> {
    return this.http.get<PagedResult<AuditEntry>>(this.baseUrl, { params: pageParams(query) });
  }
}
