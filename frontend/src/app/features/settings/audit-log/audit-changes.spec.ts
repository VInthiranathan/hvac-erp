import { describeChanges, formatValue, propertyLabel } from './audit-changes';

describe('audit change summaries', () => {
  it('turns code names into words', () => {
    expect(propertyLabel('Price')).toBe('Price');
    expect(propertyLabel('ApiKeyHeader')).toBe('Api key header');
    expect(propertyLabel('VATNumber')).toBe('Vat number');
    expect(propertyLabel('KilogramsOfGas')).toBe('Kilograms of gas');
  });

  it('shows an update as old → new, a creation or deletion as its one value, a secret as changed', () => {
    expect(
      describeChanges(
        {
          Price: { old: 50, new: 65 },
          Name: { new: 'Survey' },
          Number: { old: 7 },
          ApiKeyProtected: { changed: true },
          City: { old: null, new: 'Milan' },
        },
        'changed',
      ),
    ).toEqual([
      'Price: 50 → 65',
      'Name: Survey',
      'Number: 7',
      'Api key protected: changed',
      'City: — → Milan',
    ]);
  });

  it('keeps a value to one short line', () => {
    expect(formatValue('x'.repeat(100))).toHaveLength(60);
    expect(formatValue(true)).toBe('true');
    expect(formatValue('')).toBe('—');
  });
});
