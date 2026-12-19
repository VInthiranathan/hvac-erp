import { of, Subject, throwError } from 'rxjs';
import { vi } from 'vitest';
import { MAX_PAGE_SIZE, PagedResult } from '../../core/models/paging.model';
import { exportFile, exportRows, selectedRows } from './table-export';

type Row = { id: number };

function job() {
  const cancel = new Subject<void>();
  const total = MAX_PAGE_SIZE + 1;
  const items = Array.from({ length: total }, (_, id) => ({ id }));
  const load = vi.fn((page: number) =>
    of({
      total,
      page,
      size: MAX_PAGE_SIZE,
      items: items.slice((page - 1) * MAX_PAGE_SIZE, page * MAX_PAGE_SIZE),
    }),
  );
  return {
    load,
    total,
    cancel,
    identify: (row: Row) => row.id,
    translate: (key: string) => 'translated ' + key,
    columns: [
      {
        key: 'name',
        header: 'Name',
        exportValue: (r: Row, t: (key: string) => string) => t('row ' + r.id),
      },
      { key: 'amount', header: 'Amount', value: (r: Row) => r.id || null },
    ],
    progress: vi.fn(),
  };
}

describe('filtered table export', () => {
  it('uses the requested column order, translates custom cells and fetches through the last page', async () => {
    const request = job();
    const rows = await exportRows(request);
    expect(request.load.mock.calls).toEqual([[1], [2]]);
    expect(request.progress.mock.calls).toEqual([[MAX_PAGE_SIZE], [request.total]]);
    expect(rows.length).toBe(request.total + 1);
    expect(rows[0]).toEqual(['translated Name', 'translated Amount']);
    expect(rows[1]).toEqual(['translated row 0', '']);
    expect(rows.at(-1)).toEqual(['translated row ' + MAX_PAGE_SIZE, MAX_PAGE_SIZE]);
  });

  it('rejects a changed total, an incomplete page or duplicate ids', async () => {
    for (const patch of [{ total: 300 }, { items: [] }, { items: [{ id: 0 }] }]) {
      const request = job();
      const load = (page: number) =>
        page === 1
          ? request.load(page)
          : of({
              page,
              size: MAX_PAGE_SIZE,
              total: request.total,
              items: [{ id: MAX_PAGE_SIZE }],
              ...patch,
            });
      await expect(exportRows({ ...request, load })).rejects.toThrow();
    }
  });

  it('propagates a failed page instead of returning the earlier rows', async () => {
    const request = job();
    const load = (page: number) =>
      page === 1 ? request.load(page) : throwError(() => new Error('offline'));
    await expect(exportRows({ ...request, load })).rejects.toThrow('offline');
  });

  it('unsubscribes from the current page on cancellation', async () => {
    const request = job();
    const pending = new Subject<PagedResult<Row>>();
    const result = exportRows({ ...request, load: () => pending });
    expect(pending.observed).toBe(true);
    request.cancel.next();
    await expect(result).rejects.toThrow();
    expect(pending.observed).toBe(false);
    expect(request.progress).not.toHaveBeenCalled();
  });

  it('quotes CSV delimiters, newlines and formulas, preserving numeric negatives', async () => {
    const file = await exportFile([['a,"b"\nc', '=x', ' \t+1', '@name', '-1', -1.5]], 'csv');
    const text = await new Promise<string>((resolve, reject) => {
      const reader = new FileReader();
      reader.onload = () => resolve(String(reader.result));
      reader.onerror = reject;
      reader.readAsText(file);
    });
    expect(text).toBe(`"a,""b""\nc","'=x","' \t+1","'@name","'-1",-1.5\r\n`);
  });

  it('writes the selected rows in the given columns without loading anything', () => {
    const columns = [
      { key: 'id', header: 'h.id', value: (r: { id: number; s: string }) => r.id },
      {
        key: 's',
        header: 'h.s',
        exportValue: (r: { id: number; s: string }, t: (k: string) => string) => t(r.s),
      },
    ];

    const rows = selectedRows(
      columns,
      [
        { id: 4, s: 'a' },
        { id: 2, s: 'b' },
      ],
      (k) => k.toUpperCase(),
    );

    expect(rows).toEqual([
      ['H.ID', 'H.S'],
      [4, 'A'],
      [2, 'B'],
    ]);
  });
});
