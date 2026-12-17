import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { EVERY_STORE } from '../interceptors/tenant.interceptor';
import { ReferenceDataService } from './reference-data.service';

describe('ReferenceDataService', () => {
  let service: ReferenceDataService;
  let http: HttpTestingController;
  const base = `${environment.apiUrl}/admin`;

  beforeEach(() => {
    TestBed.configureTestingModule({ providers: [provideHttpClient(), provideHttpClientTesting()] });
    service = TestBed.inject(ReferenceDataService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('reads, adds, edits and deletes under /api/admin, always across every store', () => {
    service.list('installers').subscribe();
    service.create('operators', { code: 'AB', name: 'Anna', extension: null, email: null, active: true }).subscribe();
    service.update('client-sources', 3, { description: 'Radio', active: false }).subscribe();
    service.delete('operators', 7).subscribe();

    const requests = [
      http.expectOne({ method: 'GET', url: `${base}/installers` }),
      http.expectOne({ method: 'POST', url: `${base}/operators` }),
      http.expectOne({ method: 'PUT', url: `${base}/client-sources/3` }),
      http.expectOne({ method: 'DELETE', url: `${base}/operators/7` }),
    ];
    expect(requests.map((r) => r.request.context.get(EVERY_STORE))).toEqual([true, true, true, true]);
    expect(requests[2].request.body).toEqual({ description: 'Radio', active: false });
    requests.forEach((r) => r.flush(null));
  });
});
