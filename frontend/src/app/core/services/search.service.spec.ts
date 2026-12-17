import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { SearchService } from './search.service';

describe('SearchService', () => {
  it('sends the term and the limit', () => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    const http = TestBed.inject(HttpTestingController);

    TestBed.inject(SearchService).search('rossi 12/1', 8).subscribe();

    const request = http.expectOne((r) => r.url === `${environment.apiUrl}/search`);
    expect(request.request.params.get('q')).toBe('rossi 12/1');
    expect(request.request.params.get('limit')).toBe('8');
    http.verify();
  });
});
