import { expect, test } from 'vitest'
import { change, largeMoney, longDate, money } from './format.js'

test('money follows its currency', () => {
  expect(money(93925.6221, 'KRW')).toBe('93,926원')
  expect(money(1183.3, 'USD')).toBe('$1,183.30')
  expect(largeMoney(394_623_600_000_000, 'KRW')).toBe('394.6조원')
})

test('a change is told by an arrow', () => {
  expect([change(1.3), change(-0.25), change(0)]).toEqual(['▲ 1.30%', '▼ 0.25%', '0.00%'])
})

test('a date does not move with the time zone of the machine', () => {
  expect(longDate('2027-01-01')).toBe('1월 1일 금요일')
})
