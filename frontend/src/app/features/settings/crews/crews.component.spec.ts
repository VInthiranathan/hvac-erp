import { TestBed } from '@angular/core/testing';
import { TranslocoTestingModule } from '@jsverse/transloco';
import { of, Subject } from 'rxjs';
import { vi } from 'vitest';
import { Installer } from '../../../core/models/lookup.model';
import { LookupsService } from '../../../core/services/lookups.service';
import { ReferenceListsService } from '../../../core/services/reference-lists.service';
import { SnackbarService } from '../../../core/services/snackbar.service';
import { CrewsComponent } from './crews.component';

describe('CrewsComponent', () => {
  const installer: Installer = { id: 7, name: 'Lee', active: true };
  const other: Installer = { id: 9, name: 'Sam', active: true, crew: 2 };

  function setup() {
    const response = new Subject<Installer>();
    const setInstallerCrew = vi.fn(() => response);
    const snackbar = { success: vi.fn(), error: vi.fn() };
    TestBed.configureTestingModule({
      imports: [
        CrewsComponent,
        TranslocoTestingModule.forRoot({
          langs: { en: { crews: { moved: 'Moved', error: 'Could not move' } } },
          translocoConfig: { availableLangs: ['en'], defaultLang: 'en' },
          preloadLangs: true,
        }),
      ],
      providers: [
        { provide: LookupsService, useValue: { getInstallers: () => of([installer, other]) } },
        { provide: ReferenceListsService, useValue: { setInstallerCrew } },
        { provide: SnackbarService, useValue: snackbar },
      ],
    });
    const fixture = TestBed.createComponent(CrewsComponent);
    fixture.detectChanges();
    const columns = () =>
      Array.from((fixture.nativeElement as HTMLElement).querySelectorAll('section'), (section) =>
        Array.from(section.querySelectorAll('.card > span'), (el) => el.textContent.trim()),
      );
    return { fixture, columns, response, setInstallerCrew, snackbar };
  }

  it('moves a card only after the server saves it and ignores duplicate moves', () => {
    const { fixture, columns, response, setInstallerCrew } = setup();
    expect(columns()).toEqual([['Lee'], ['Sam']]);
    fixture.componentInstance.move(installer, null);
    expect(setInstallerCrew).not.toHaveBeenCalled();
    fixture.componentInstance.move(installer, 2);
    fixture.componentInstance.move(installer, 2);
    expect(setInstallerCrew.mock.calls).toEqual([[7, 2]]);
    expect(columns()).toEqual([['Lee'], ['Sam']]);
    response.next({ ...installer, crew: 2 });
    response.complete();
    fixture.detectChanges();
    expect(columns()).toEqual([[], ['Lee', 'Sam']]);
  });

  it('keeps the original crew on a failed move and allows a retry', () => {
    const { fixture, columns, response, setInstallerCrew, snackbar } = setup();
    fixture.componentInstance.move(other, null);
    response.error(new Error('offline'));
    fixture.detectChanges();
    expect(columns()).toEqual([['Lee'], ['Sam']]);
    expect(snackbar.error).toHaveBeenCalled();
    fixture.componentInstance.move(other, null);
    expect(setInstallerCrew).toHaveBeenCalledTimes(2);
  });
});
