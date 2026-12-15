import { joinDetails } from './compact-layout';

describe('joinDetails', () => {
  it('joins the parts that are present with a middle dot', () => {
    expect(joinDetails('CP0001', 'Milano')).toBe('CP0001 · Milano');
  });

  it('skips missing and blank parts instead of leaving stray separators', () => {
    expect(joinDetails('CP0001', null, undefined, '  ')).toBe('CP0001');
    expect(joinDetails(null, undefined)).toBe('');
  });
});
