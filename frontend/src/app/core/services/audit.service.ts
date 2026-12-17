import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { AuditEntry, AuditListQuery } from '../models/audit.model';
import { PagedResult, pageParams } from '../models/paging.model';

/** The company's audit trail, for its Admins: who changed what, and when. */
@Injectable({ providedIn: 'root' })
export class AuditService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/admin/audit`;

  /** One page of the audit trail, filtered, searched and sorted on the server. */
  list(query: AuditListQuery = {}): Observable<PagedResult<AuditEntry>> {
    return this.http.get<PagedResult<AuditEntry>>(this.baseUrl, { params: pageParams(query) });
  }
}
