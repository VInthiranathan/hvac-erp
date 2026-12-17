import { REFERENCE_LISTS, referenceBody } from './reference-lists';
import { sortFields } from '../../../shared/data-table/data-table.model';

describe('reference lists', () => {
  it('sends trimmed text, numbers as numbers and empty values as null', () => {
    const body = referenceBody(REFERENCE_LISTS.installers.fields, {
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
    expect(referenceBody(REFERENCE_LISTS.clientSources.fields, { description: 'Web' })).toEqual({
      description: 'Web',
      active: true,
    });
  });

  it('sorts only by the fields the API allows', () => {
    // ReferenceListService's ListSort keys; another one answers 400.
    expect(sortFields(REFERENCE_LISTS.installers.columns).sort()).toEqual([
      'crew',
      'department',
      'name',
    ]);
    expect(sortFields(REFERENCE_LISTS.operators.columns).sort()).toEqual(['code', 'name']);
    expect(sortFields(REFERENCE_LISTS.clientSources.columns)).toEqual(['description']);
  });
});
