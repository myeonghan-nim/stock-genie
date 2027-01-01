import { expect, test } from 'vitest'
import { change, forPair, largeMoney, longDate, money, price } from './format.js'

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

test('a price keeps the digits that were typed', () => {
  expect([price(0.4, 'KRW'), price(61000, 'KRW'), price(1000.25, 'KRW')]).toEqual(['0.4원', '61,000원', '1,000.25원'])
  expect([price(0.0042, 'USD'), price(120.5, 'USD')]).toEqual(['$0.0042', '$120.50'])
})

test('two prices that differ do not look equal', () => {
  expect(forPair(59.6413, 59.64, 'USD')(59.6413, 'USD')).toBe('$59.6413')
  expect(forPair(59.64, 59.64, 'USD')(59.64, 'USD')).toBe('$59.64')
  expect(forPair(93925.6, 93958, 'KRW')(93925.6, 'KRW')).toBe('93,926원')
})
