export type Currency = 'KRW' | 'USD'

const won = new Intl.NumberFormat('ko-KR', { maximumFractionDigits: 0 })
const dollar = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD' })
const exactWon = new Intl.NumberFormat('ko-KR', { maximumFractionDigits: 4 })
const exactDollar = new Intl.NumberFormat('en-US', { style: 'currency', currency: 'USD', maximumFractionDigits: 4 })
const plain = new Intl.NumberFormat('ko-KR')
const compact = new Intl.NumberFormat('ko-KR', { notation: 'compact', maximumFractionDigits: 1 })
const day = new Intl.DateTimeFormat('ko-KR', { month: 'long', day: 'numeric', timeZone: 'UTC' })
const weekday = new Intl.DateTimeFormat('ko-KR', { month: 'long', day: 'numeric', weekday: 'long', timeZone: 'UTC' })

export const money = (value: number, currency: Currency) =>
  currency === 'KRW' ? `${won.format(value)}원` : dollar.format(value)

/** For the price of one share: up to the four digits that a person may type, so that a small price is not shown as zero. */
export const price = (value: number, currency: Currency) =>
  currency === 'KRW' ? `${exactWon.format(value)}원` : exactDollar.format(value)

/** How to write a price next to another one: rounded alike, two different prices would contradict the direction shown with them. */
export const forPair = (one: number, other: number, currency: Currency) =>
  one !== other && money(one, currency) === money(other, currency) ? price : money

/** For amounts too long to read digit by digit, such as a market value. */
export const largeMoney = (value: number, currency: Currency) =>
  currency === 'KRW' ? `${compact.format(value)}원` : `${compact.format(value)}달러`

export const count = (value: number) => plain.format(value)

/** The arrow and the word carry the direction, so it never depends on color. */
export const change = (percent: number) =>
  percent === 0 ? '0.00%' : `${percent > 0 ? '▲' : '▼'} ${Math.abs(percent).toFixed(2)}%`

/** @param date such as 2026-12-31 */
export const shortDate = (date: string) => day.format(new Date(date))

export const longDate = (date: string) => weekday.format(new Date(date))
