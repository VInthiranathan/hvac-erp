import { Injectable, inject } from '@angular/core';
import { HttpClient, HttpParams } from '@angular/common/http';
import { Observable, map } from 'rxjs';
import { environment } from '../../../environments/environment';
import { ErpExportList, ErpExportStatus } from '../models/erp-export.model';

/** The orders sent to the main ERP, for an Admin: review them and put failed ones back in the queue. */
@Injectable({ providedIn: 'root' })
export class ErpExportsService {
  private http = inject(HttpClient);
  private baseUrl = `${environment.apiUrl}/erp-exports`;

  /** The exports in one state, or every state when `status` is null. */
  getList(status: ErpExportStatus | null): Observable<ErpExportList> {
    const params = status ? new HttpParams().set('status', status) : undefined;
    return this.http.get<ErpExportList>(this.baseUrl, { params });
  }

  /** Puts the failed exports of these quotes back in the queue; resolves to how many went back. */
  retry(quoteIds: number[]): Observable<number> {
    return this.http
      .post<{ requeued: number }>(`${this.baseUrl}/retry`, { quoteIds })
      .pipe(map((result) => result.requeued));
  }
}
