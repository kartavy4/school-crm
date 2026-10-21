import { expect, it } from 'vitest';
import { safeReturnPath } from './safeReturnPath';

it.each([
  'https://evil.example', '//evil.example', '/\\evil.example', '/%5cevil.example',
  '/%2f%2fevil.example', '/login', '/a/../login', '/login/', '/\nevil.example',
  'javascript:alert(1)', undefined, { from: '/' }, '/bad%escape',
])('rejects unsafe or cyclic destinations: %j', path => {
  expect(safeReturnPath(path)).toBe('/');
});

it('preserves an internal path with query and fragment', () => {
  expect(safeReturnPath('/equipment?query=printer#list')).toBe('/equipment?query=printer#list');
});
