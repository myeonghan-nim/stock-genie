import { expect, test } from 'vitest'
import { pageOf, safeNext } from './next.js'

test('a page of this site is kept', () => {
  expect(safeNext('/portfolios/3?a=1', '/x')).toBe('/portfolios/3?a=1')
})

test.each([
  null,
  '',
  'portfolios',
  'https://other.example',
  '//other.example',
  '/\\other.example',
  '/\t/other.example',
  '/.//other.example',
  '/a/..//other.example',
  'javascript:alert(1)',
])('%j never leads to another site', (next) => {
  expect(safeNext(next, '/x')).toBe('/x')
})

test('the action is not part of the page', () => {
  expect(pageOf(new URL('http://a.example/portfolios/3?/rename'))).toBe('/portfolios/3')
  expect(pageOf(new URL('http://a.example/news?query=a%26b'))).toBe('/news?query=a%26b')
})
