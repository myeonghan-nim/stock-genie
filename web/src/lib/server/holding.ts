import type { Schemas } from './api.js'

export type HoldingKind = 'listed' | 'typed'

const fields = {
  listed: ['stock_code', 'quantity', 'buy_price'],
  typed: ['name', 'code', 'currency', 'category', 'quantity', 'buy_price', 'manual_price'],
} as const

export type HoldingValues = Partial<Record<(typeof fields)[HoldingKind][number], string>>

/**
 * Turns a submitted form into the body the API expects.
 * Numbers are checked here because text that is not a number cannot even be sent as one;
 * whether they are allowed is for the API to say.
 */
export function readHolding(form: FormData): { values: HoldingValues; body?: Schemas['HoldingRequest']; message?: string } {
  const kind: HoldingKind = form.get('kind') === 'typed' ? 'typed' : 'listed'
  const values: HoldingValues = {}
  for (const name of fields[kind]) values[name] = String(form.get(name) ?? '').trim()

  const number = (text = '') => (text === '' ? NaN : Number(text))
  const quantity = number(values.quantity)
  const buy_price = number(values.buy_price)
  if (!Number.isSafeInteger(quantity)) return { values, message: '수량은 정수로 적어 주세요.' }
  if (!Number.isFinite(buy_price)) return { values, message: '매수 가격은 숫자로 적어 주세요.' }
  if (kind === 'listed') return { values, body: { stock_code: values.stock_code ?? '', quantity, buy_price } }

  const manual_price = number(values.manual_price)
  if (!Number.isFinite(manual_price)) return { values, message: '현재가는 숫자로 적어 주세요.' }
  return {
    values,
    body: {
      name: values.name ?? '',
      code: values.code ?? '',
      currency: values.currency === 'USD' ? 'USD' : 'KRW',
      category: values.category === 'derivative' ? 'derivative' : 'stock',
      quantity,
      buy_price,
      manual_price,
    },
  }
}
