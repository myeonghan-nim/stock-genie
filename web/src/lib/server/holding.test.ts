import { expect, test } from 'vitest'
import { readHolding } from './holding.js'

function form(entries: Record<string, string>) {
  const data = new FormData()
  for (const [name, value] of Object.entries(entries)) data.set(name, value)
  return data
}

test('a listed stock is sent without the typed-in fields', () => {
  expect(readHolding(form({ kind: 'listed', stock_code: 'GR01', quantity: '3', buy_price: '10.25', name: '섞임' })).body).toEqual({
    stock_code: 'GR01',
    quantity: 3,
    buy_price: 10.25,
  })
})

test('a typed-in holding is sent with all of its fields', () => {
  const entries = { name: '옵션', code: 'OPT', currency: 'USD', category: 'derivative' }
  expect(readHolding(form({ kind: 'typed', ...entries, quantity: '2', buy_price: '5', manual_price: '7' })).body).toEqual({
    ...entries,
    quantity: 2,
    buy_price: 5,
    manual_price: 7,
  })
})

test.each([
  [{ quantity: '', buy_price: '1' }, '수량'],
  [{ quantity: '1.5', buy_price: '1' }, '수량'],
  [{ quantity: '1', buy_price: '1,000' }, '매수 가격'],
  [{ quantity: '1', buy_price: '1', kind: 'typed', manual_price: '' }, '현재가'],
])('%j is refused with the typed values kept', (entries, word) => {
  const { body, message, values } = readHolding(form(entries))
  expect(body).toBeUndefined()
  expect(message).toContain(word)
  expect(values.quantity).toBe(entries.quantity)
})
