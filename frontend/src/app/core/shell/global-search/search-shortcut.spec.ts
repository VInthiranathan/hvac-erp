import { isSearchShortcut } from './search-shortcut';

const press = (init: KeyboardEventInit, target?: HTMLElement) => {
  const event = new KeyboardEvent('keydown', init);
  if (target) {
    Object.defineProperty(event, 'target', { value: target });
  }
  return isSearchShortcut(event);
};

describe('isSearchShortcut', () => {
  it('takes Ctrl+K and Cmd+K anywhere, even in a field', () => {
    expect(press({ key: 'k', ctrlKey: true })).toBe(true);
    expect(press({ key: 'K', metaKey: true })).toBe(true);
    expect(press({ key: 'k', ctrlKey: true }, document.createElement('input'))).toBe(true);
    expect(press({ key: 'k' })).toBe(false);
    expect(press({ key: 'k', ctrlKey: true, shiftKey: true })).toBe(false);
  });

  it('takes / only outside fields', () => {
    expect(press({ key: '/' }, document.createElement('div'))).toBe(true);
    expect(press({ key: '/' }, document.createElement('input'))).toBe(false);
    expect(press({ key: '/' }, document.createElement('textarea'))).toBe(false);
  });
});
