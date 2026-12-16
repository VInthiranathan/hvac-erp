import { Member } from '../../../core/models/admin.model';
import { membersOfStore } from './store-settings.component';

const member = (id: number, allStores: boolean, storeIds: number[]): Member => ({
  id,
  userId: `u${id}`,
  email: `m${id}@example.test`,
  displayName: '',
  role: 'Sales',
  allStores,
  storeIds,
  installerId: null,
  isActive: true,
  isYou: false,
});

describe('membersOfStore', () => {
  it('keeps members given every store and those given this one', () => {
    const members = [
      member(1, true, []),
      member(2, false, [5]),
      member(3, false, [6]),
      member(4, false, [5, 6]),
    ];
    expect(membersOfStore(members, 5).map((m) => m.id)).toEqual([1, 2, 4]);
    expect(membersOfStore(members, 9).map((m) => m.id)).toEqual([1]);
  });
});
