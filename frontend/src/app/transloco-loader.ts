import { inject, Injectable } from '@angular/core';
import { Translation, TranslocoLoader } from '@jsverse/transloco';
import { HttpClient } from '@angular/common/http';

@Injectable({ providedIn: 'root' })
export class TranslocoHttpLoader implements TranslocoLoader {
  private http = inject(HttpClient);

  getTranslation(lang: string) {
    // Relative to <base href>, so a build served under a sub-path (the demo) finds its files.
    return this.http.get<Translation>(`i18n/${lang}.json`);
  }
}
