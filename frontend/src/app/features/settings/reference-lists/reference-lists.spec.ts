import { REFERENCE_LISTS, referenceBody } from './reference-lists';
import { sortFields } from '../../../shared/data-table/data-table.model';

describe('reference lists', () => {
  it('sends trimmed text, numbers as numbers and empty values as null', () => {
    const body = referenceBody(REFERENCE_LISTS.installers, {
      name: '  Marco  ',
      crew: '3',
      department: '   ',
      mobile: '',
      email: null,
      active: false,
    });

    expect(body).toEqual({
      name: 'Marco',
      crew: 3,
      department: null,
      mobile: null,
      email: null,
      active: false,
    });
  });

  it('keeps an entry active unless told otherwise', () => {
    expect(referenceBody(REFERENCE_LISTS.clientSources, { description: 'Web' })).toEqual({
      description: 'Web',
      active: true,
    });
  });

  it('sends a code in capitals, flags as flags and amounts as numbers', () => {
    const body = referenceBody(REFERENCE_LISTS.extraTypes, {
      code: ' wiring_2 ',
      label: 'Wiring',
      defaultPrice: '12.5',
      sortOrder: 3,
      quantityBased: true,
      excludedFromVat: null,
      description: '',
      active: true,
    });

    expect(body).toEqual({
      code: 'WIRING_2',
      label: 'Wiring',
      defaultPrice: 12.5,
      sortOrder: 3,
      quantityBased: true,
      excludedFromVat: false,
      description: null,
      active: true,
    });
  });

  it('sends a price list without active, its ladder in order without blank steps', () => {
    const body = referenceBody(REFERENCE_LISTS.priceLists, {
      description: 'Retail',
      vat: 22,
      markup: '30',
      initialDiscount: 0,
      transportFee: 0,
      wasteDisposalFee: 0,
      depositFee: 0,
      coversExternalCode: false,
      discountTiers: [10, '', 5],
    });

    expect(body['discountTiers']).toEqual([10, 5]);
    expect(body['markup']).toBe(30);
    expect('active' in body).toBe(false);
  });

  it('sorts only by the fields the API allows', () => {
    // ReferenceListService's and CatalogueService's ListSort keys; another one answers 400.
    const sorts = (kind: keyof typeof REFERENCE_LISTS) =>
      sortFields(REFERENCE_LISTS[kind].columns, REFERENCE_LISTS[kind].summary).sort();
    expect(sorts('installers')).toEqual(['crew', 'department', 'name']);
    expect(sorts('operators')).toEqual(['code', 'name']);
    expect(sorts('clientSources')).toEqual(['description']);
    expect(sorts('productTypes')).toEqual(['name']);
    expect(sorts('serviceItems')).toEqual(['code', 'name', 'price']);
    expect(sorts('extraTypes')).toEqual(['code', 'defaultPrice', 'label', 'sortOrder']);
    expect(sorts('priceLists')).toEqual(['description']);
  });

  it('opens each list on a sort the API allows', () => {
    for (const config of Object.values(REFERENCE_LISTS)) {
      const sort = config.sort.replace(/:desc$/, '');
      expect(sortFields(config.columns, config.summary)).toContain(sort);
    }
  });
});
