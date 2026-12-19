import { TableSelection } from './table-selection';

interface Row {
  id: number;
  name: string;
}

const row = (id: number): Row => ({ id, name: `Row ${id}` });

describe('TableSelection', () => {
  const make = (limit?: number) =>
    new TableSelection<Row, number>(
      (r) => r.id,
      (r) => r.name,
      limit,
    );

  it('keeps ticked rows by id, in the order they were ticked', () => {
    const selection = make();

    selection.toggle(row(3));
    selection.toggle(row(1));
    selection.toggle({ id: 3, name: 'Row 3 reloaded' }, true); // already ticked: kept as it was

    expect(selection.ids()).toEqual([3, 1]);
    expect(selection.rows().map((r) => r.name)).toEqual(['Row 3', 'Row 1']);
    expect(selection.isSelected({ id: 1, name: 'another copy' })).toBe(true);

    selection.toggle(row(3));
    expect(selection.ids()).toEqual([1]);
  });

  it('says how a page stands and ticks or unticks the whole page', () => {
    const selection = make();
    const page = [row(1), row(2), row(3)];

    expect(selection.state(page)).toBe('none');
    selection.toggle(row(2));
    expect(selection.state(page)).toBe('some');

    selection.togglePage(page);
    expect(selection.state(page)).toBe('all');
    expect(selection.count()).toBe(3);

    selection.toggle(row(9));
    selection.togglePage(page);
    expect(selection.ids()).toEqual([9]); // rows of other pages stay
  });

  it('stops at the limit', () => {
    const selection = make(2);

    selection.togglePage([row(1), row(2), row(3)]);
    expect(selection.ids()).toEqual([1, 2]);
    expect(selection.full()).toBe(true);

    selection.toggle(row(4));
    expect(selection.count()).toBe(2);

    selection.clear();
    expect(selection.count()).toBe(0);
    expect(selection.full()).toBe(false);
  });
});
