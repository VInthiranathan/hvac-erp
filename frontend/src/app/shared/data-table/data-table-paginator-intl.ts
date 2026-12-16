import { DestroyRef, inject, Injectable } from '@angular/core';
import { takeUntilDestroyed } from '@angular/core/rxjs-interop';
import { MatPaginatorIntl } from '@angular/material/paginator';
import { TranslocoService } from '@jsverse/transloco';

/** The paginator's labels in the UI language, updated when the language changes. */
@Injectable()
export class DataTablePaginatorIntl extends MatPaginatorIntl {
  private readonly transloco = inject(TranslocoService);

  constructor() {
    super();
    this.transloco
      .selectTranslation()
      .pipe(takeUntilDestroyed(inject(DestroyRef)))
      .subscribe(() => {
        this.itemsPerPageLabel = this.transloco.translate('table.pageSize');
        this.firstPageLabel = this.transloco.translate('table.firstPage');
        this.previousPageLabel = this.transloco.translate('table.previousPage');
        this.nextPageLabel = this.transloco.translate('table.nextPage');
        this.lastPageLabel = this.transloco.translate('table.lastPage');
        this.changes.next();
      });
  }

  /** "26–50 of 130", numbers formatted for the UI language. */
  override getRangeLabel = (page: number, size: number, length: number): string => {
    const format = new Intl.NumberFormat(this.transloco.getActiveLang()).format;
    const from = length === 0 ? 0 : Math.min(page * size + 1, length);
    const to = length === 0 ? 0 : Math.min((page + 1) * size, length);
    return this.transloco.translate('table.range', {
      from: format(from),
      to: format(to),
      total: format(length),
    });
  };
}
