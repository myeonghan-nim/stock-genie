import { api, read } from '#lib/server/api.js'
import type { PageServerLoad } from './$types'

export const load: PageServerLoad = async () => {
  const markets = await read(api.GET('/markets'))
  const lists = await Promise.all(
    markets.map(({ name }) => read(api.GET('/stocks', { params: { query: { market: name } } }))),
  )

  const first = lists[0]?.stocks.find((stock) => stock.predicted_close !== null)
  const example = first && {
    stock: first,
    currency: lists[0]!.currency,
    chart: await read(api.GET('/stocks/{code}/chart', { params: { path: { code: first.code } } })),
  }
  return { markets: lists.map(({ market, currency, is_virtual, score, stocks }) => ({ market, currency, is_virtual, score, count: stocks.length })), example }
}
