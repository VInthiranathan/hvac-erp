import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { AuditService } from './audit.service';

describe('AuditService', () => {
  let service: AuditService;
  let http: HttpTestingController;
  const base = `${environment.apiUrl}/admin/audit`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(AuditService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page of the trail with the filters that are set', () => {
    service
      .list({
        entityType: 'Quote',
        entityId: '',
        action: 'Updated',
        from: '2026-12-17T00:00:00+01:00',
        page: 2,
      })
      .subscribe();

    const request = http.expectOne((r) => r.url === base).request;
    expect(request.params.keys()).toEqual(['entityType', 'action', 'from', 'page']);
    // The offset's '+' must reach the server as %2B, or it would read as a space.
    expect(request.urlWithParams).toContain('from=2026-12-17T00:00:00%2B01:00');
  });
});
