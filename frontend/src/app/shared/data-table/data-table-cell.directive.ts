import { Directive, inject, input, TemplateRef } from '@angular/core';

/** The context of a cell template: the row, as `let-row`. */
export interface DataTableCellContext<T = unknown> {
  $implicit: T;
}

/**
 * Renders the cells of one column of the enclosing `hvac-data-table`, for content a plain value cannot
 * give (a link, a status chip): `<ng-template hvacCell="call" let-client>…</ng-template>`.
 */
@Directive({ selector: 'ng-template[hvacCell]' })
export class DataTableCellDirective {
  /** The column's key. */
  readonly key = input.required<string>({ alias: 'hvacCell' });
  readonly template = inject<TemplateRef<DataTableCellContext>>(TemplateRef);
}
