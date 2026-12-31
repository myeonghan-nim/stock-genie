import { api, ask } from '#lib/server/api.js'
import type { PageServerLoad } from './$types'

const verdicts = ['good', 'bad', 'neutral'] as const

export const load: PageServerLoad = async ({ url }) => {
  const query = url.searchParams.get('query')?.trim() ?? ''
  if (!query) return { query, news: null, only: null, refusal: null }

  const { data, error } = await ask(api.GET('/news', { params: { query: { query } } }))
  if (!data) return { query, news: null, only: null, refusal: error!.error.message }

  const only = verdicts.find((verdict) => verdict === url.searchParams.get('verdict')) ?? null
  const items = only ? data.items.filter((item) => item.verdict === only) : data.items
  return { query, news: { ...data, items, total: data.items.length }, only, refusal: null }
}
