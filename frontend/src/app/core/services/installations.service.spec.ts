import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { InstallationsService } from './installations.service';

describe('InstallationsService', () => {
  let service: InstallationsService;
  let http: HttpTestingController;
  const base = `${environment.apiUrl}/installations`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(InstallationsService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page of installations, a false work-order filter included', () => {
    service.list({ from: '2026-12-01', hasReportPdf: false, page: 2 }).subscribe();

    const params = http.expectOne((r) => r.url === base).request.params;
    expect(params.keys()).toEqual(['from', 'hasReportPdf', 'page']);
    expect(params.get('hasReportPdf')).toBe('false');
  });

  it('loads the calendar window from its own endpoint', () => {
    service.calendar('2026-11-30T00:00:00', '2027-01-03T00:00:00').subscribe();

    const params = http.expectOne((r) => r.url === `${base}/calendar`).request.params;
    expect([params.get('from'), params.get('to')]).toEqual([
      '2026-11-30T00:00:00',
      '2027-01-03T00:00:00',
    ]);
  });
});
