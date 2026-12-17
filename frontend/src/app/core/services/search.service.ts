import { Injectable, inject } from '@angular/core';
import { HttpClient } from '@angular/common/http';
import { Observable } from 'rxjs';
import { environment } from '../../../environments/environment';
import { GlobalSearchResult } from '../models/search.model';

@Injectable({ providedIn: 'root' })
export class SearchService {
  private http = inject(HttpClient);

  /** The first `limit` clients, quotes and repairs matching `term` (the API clamps `limit` to 1–10). */
  search(term: string, limit = 5): Observable<GlobalSearchResult> {
    return this.http.get<GlobalSearchResult>(`${environment.apiUrl}/search`, {
      params: { q: term, limit },
    });
  }
}
