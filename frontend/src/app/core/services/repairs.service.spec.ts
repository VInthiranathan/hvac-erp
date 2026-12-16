import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { RepairsService } from './repairs.service';

describe('RepairsService', () => {
  let service: RepairsService;
  let http: HttpTestingController;
  const base = `${environment.apiUrl}/repairs`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(RepairsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page of repairs with only the filters that are set', () => {
    service.list({ type: 'Revision', urgent: true, sort: 'total:desc' }).subscribe();

    const params = http.expectOne((r) => r.url === base).request.params;
    expect(params.keys()).toEqual(['type', 'urgent', 'sort']);
    expect([params.get('type'), params.get('urgent')]).toEqual(['Revision', 'true']);
  });
});
