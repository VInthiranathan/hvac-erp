import { TestBed } from '@angular/core/testing';
import { provideHttpClient } from '@angular/common/http';
import { HttpTestingController, provideHttpClientTesting } from '@angular/common/http/testing';
import { environment } from '../../../environments/environment';
import { QuotesService } from './quotes.service';

describe('QuotesService', () => {
  let service: QuotesService;
  let http: HttpTestingController;
  const base = `${environment.apiUrl}/quotes`;

  beforeEach(() => {
    TestBed.configureTestingModule({
      providers: [provideHttpClient(), provideHttpClientTesting()],
    });
    service = TestBed.inject(QuotesService);
    http = TestBed.inject(HttpTestingController);
  });

  afterEach(() => http.verify());

  it('asks for a page of quotes with only the parameters that are set', () => {
    service.list().subscribe();
    expect(http.expectOne(base).request.params.keys()).toEqual([]);

    service.list({ clientId: 7, status: 'Confirmed', search: '', size: 100 }).subscribe();
    const params = http.expectOne((r) => r.url === base).request.params;
    expect(params.keys()).toEqual(['clientId', 'status', 'size']);
    expect([params.get('clientId'), params.get('status')]).toEqual(['7', 'Confirmed']);
  });

  it('posts workflow transitions to their dedicated endpoints', () => {
    service.markSurveyDone(1).subscribe();
    service.recall(1, { notes: 'later' }).subscribe();
    service.confirm(1).subscribe();
    service.toggleIncentiveConfirmation(1, 3).subscribe();

    for (const [path, body] of [
      ['survey', {}],
      ['recall', { notes: 'later' }],
      ['confirm', {}],
      ['incentives/3/confirmation', {}],
    ] as const) {
      const req = http.expectOne(`${base}/1/${path}`);
      expect(req.request.method).toBe('POST');
      expect(req.request.body).toEqual(body);
      req.flush(null);
    }
  });

  it('uploads attachments as multipart form data', () => {
    const file = new File(['x'], 'photo.jpg', { type: 'image/jpeg' });
    service.uploadAttachment(3, file).subscribe();

    const req = http.expectOne(`${base}/3/attachments`);
    expect(req.request.body).toBeInstanceOf(FormData);
    expect((req.request.body as FormData).get('file')).toBeInstanceOf(File);
  });

  it('deletes quotes and attachments', () => {
    service.delete(4).subscribe();
    service.deleteAttachment(4, 9).subscribe();

    expect(http.expectOne(`${base}/4`).request.method).toBe('DELETE');
    expect(http.expectOne(`${base}/4/attachments/9`).request.method).toBe('DELETE');
  });

  it('reads and triggers the ERP export of a quote', () => {
    let status: string | undefined;
    service.getErpExport(4).subscribe((e) => (status = e?.status));
    service.sendToErp(4).subscribe();
    let invoice: string | null | undefined;
    service.refreshErpStatus(4).subscribe((e) => (invoice = e.invoiceNumber));

    http
      .expectOne({ method: 'GET', url: `${base}/4/erp-export` })
      .flush({ quoteId: 4, status: 'Sent' });
    const send = http.expectOne({ method: 'POST', url: `${base}/4/erp-export` });
    send.flush({ quoteId: 4, status: 'Sent' });
    http
      .expectOne({ method: 'POST', url: `${base}/4/erp-export/status` })
      .flush({ quoteId: 4, status: 'Sent', erpState: 'Invoiced', invoiceNumber: 'FT-1' });

    expect(status).toBe('Sent');
    expect(invoice).toBe('FT-1');
  });
});
