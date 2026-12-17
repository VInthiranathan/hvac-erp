import { TestBed } from '@angular/core/testing';
import { provideRouter } from '@angular/router';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of } from 'rxjs';
import { vi } from 'vitest';
import { ErpExportsService } from '../../../core/services/erp-exports.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { ErpConnection } from '../../../core/models/erp-export.model';
import { ErpConnectionComponent } from './erp-connection.component';

const none: ErpConnection = {
  configured: false,
  enabled: false,
  provider: 'Http',
  baseUrl: null,
  apiKeyHeader: 'X-Api-Key',
  hasApiKey: false,
  apiKeyUnreadable: false,
  canStoreApiKey: true,
  updatedAt: null,
  updatedBy: null,
};

const stored: ErpConnection = {
  ...none,
  configured: true,
  enabled: true,
  baseUrl: 'https://erp.example.com/api',
  hasApiKey: true,
  updatedAt: '2026-12-01T10:00:00Z',
  updatedBy: 'anna@example.com',
};

describe('ErpConnectionComponent', () => {
  let api: {
    getConnection: ReturnType<typeof vi.fn>;
    updateConnection: ReturnType<typeof vi.fn>;
    deleteConnection: ReturnType<typeof vi.fn>;
    testConnection: ReturnType<typeof vi.fn>;
  };
  let snackbar: { success: ReturnType<typeof vi.fn>; error: ReturnType<typeof vi.fn> };

  function setup(connection: ErpConnection) {
    api = {
      getConnection: vi.fn(() => of(connection)),
      // Like the API: a blank key keeps the stored one, removeApiKey drops it.
      updateConnection: vi.fn((request) =>
        of({
          ...stored,
          ...request,
          hasApiKey: request.removeApiKey ? false : !!request.apiKey || connection.hasApiKey,
        }),
      ),
      deleteConnection: vi.fn(() => of(undefined)),
      testConnection: vi.fn(() =>
        of({
          success: false,
          outcome: 'keyRefused',
          message: 'ERP answered 401',
          statusCode: 401,
          elapsedMs: 42,
        }),
      ),
    };
    snackbar = { success: vi.fn(), error: vi.fn() };
    TestBed.configureTestingModule({
      imports: [
        ErpConnectionComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: {} },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
        }),
      ],
      providers: [
        provideRouter([]),
        { provide: ErpExportsService, useValue: api },
        { provide: SnackbarService, useValue: snackbar },
      ],
    });
    // The logic under test is form state and the request it sends, not the template.
    return TestBed.createComponent(ErpConnectionComponent).componentInstance as unknown as {
      form: ErpConnectionComponent['form'];
      keyHintKey: () => string;
      save(): void;
      remove(): void;
      test(): void;
      testResult: () => { outcome: string } | null;
    };
  }

  afterEach(() => vi.restoreAllMocks());

  it('starts a new connection switched on, with the default header and no key', () => {
    const component = setup(none);

    expect(component.form.getRawValue()).toEqual({
      enabled: true,
      baseUrl: '',
      apiKeyHeader: 'X-Api-Key',
      apiKey: '',
      removeApiKey: false,
    });
    expect(component.form.controls.removeApiKey.disabled).toBe(true);
    expect(component.keyHintKey()).toBe('erpConnection.keyNone');
  });

  it('never shows the stored key: a blank field keeps it', () => {
    const component = setup(stored);
    component.form.patchValue({ baseUrl: ' https://erp2.example.com/api ', apiKeyHeader: '  ' });
    component.form.markAsDirty();

    component.save();

    expect(component.keyHintKey()).toBe('erpConnection.keyKept');
    expect(api.updateConnection).toHaveBeenCalledWith({
      enabled: true,
      baseUrl: 'https://erp2.example.com/api',
      apiKeyHeader: null,
      apiKey: null,
      removeApiKey: false,
    });
    expect(snackbar.success).toHaveBeenCalled();
  });

  it('sends a new key once, then clears the field', () => {
    const component = setup(stored);
    component.form.patchValue({ apiKey: ' secret-key ' });
    component.form.markAsDirty();

    component.save();

    expect(api.updateConnection).toHaveBeenCalledWith(
      expect.objectContaining({ apiKey: 'secret-key' }),
    );
    expect(component.form.controls.apiKey.value).toBe('');
  });

  it('removing the stored key clears and locks the key field', () => {
    const component = setup(stored);
    component.form.patchValue({ apiKey: 'typed by mistake' });
    component.form.controls.removeApiKey.setValue(true);
    component.form.markAsDirty();

    expect(component.form.controls.apiKey.disabled).toBe(true);
    expect(component.keyHintKey()).toBe('erpConnection.keyWillBeRemoved');

    component.save();

    expect(api.updateConnection).toHaveBeenCalledWith(
      expect.objectContaining({ apiKey: null, removeApiKey: true }),
    );
  });

  it('locks the key field when the server cannot store keys', () => {
    const component = setup({ ...none, canStoreApiKey: false });

    expect(component.form.controls.apiKey.disabled).toBe(true);
    expect(component.keyHintKey()).toBe('erpConnection.keyCannotStore');
  });

  it('asks for a key again when the stored one cannot be read', () => {
    const component = setup({ ...stored, apiKeyUnreadable: true });

    expect(component.keyHintKey()).toBe('erpConnection.keyUnreadable');
  });

  it('refuses an address that is not a web address before asking the server', () => {
    const component = setup(none);
    component.form.patchValue({ baseUrl: 'erp.example.com' });
    component.form.markAsDirty();

    component.save();

    expect(component.form.controls.baseUrl.hasError('pattern')).toBe(true);
    expect(api.updateConnection).not.toHaveBeenCalled();
  });

  it('saves nothing for an existing connection that did not change', () => {
    const component = setup(stored);

    component.save();

    expect(api.updateConnection).not.toHaveBeenCalled();
  });

  it('deletes the connection only once confirmed', () => {
    const confirm = vi
      .spyOn(window, 'confirm')
      .mockReturnValueOnce(false)
      .mockReturnValueOnce(true);
    const component = setup(stored);

    component.remove();
    expect(api.deleteConnection).not.toHaveBeenCalled();

    component.remove();
    expect(confirm).toHaveBeenCalledTimes(2);
    expect(api.deleteConnection).toHaveBeenCalled();
    expect(api.getConnection).toHaveBeenCalledTimes(2);
  });

  it('tests the saved connection and shows what it found', () => {
    const component = setup(stored);

    component.test();

    expect(api.testConnection).toHaveBeenCalledTimes(1);
    expect(component.testResult()?.outcome).toBe('keyRefused');
  });

  it('does not test unsaved changes or a connection that does not exist', () => {
    const edited = setup(stored);
    edited.form.patchValue({ baseUrl: 'https://erp2.example.com/api' });
    edited.form.markAsDirty();
    edited.test();

    expect(api.testConnection).not.toHaveBeenCalled();

    TestBed.resetTestingModule();
    setup(none).test();
    expect(api.testConnection).not.toHaveBeenCalled();
  });

  it('forgets the last result once the connection is saved again', () => {
    const component = setup(stored);
    component.test();
    component.form.patchValue({ baseUrl: 'https://erp2.example.com/api' });
    component.form.markAsDirty();

    component.save();

    expect(component.testResult()).toBeNull();
  });
});
