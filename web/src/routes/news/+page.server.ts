import { api } from '#lib/server/api.js'
import { attempt } from '#lib/server/session.js'
import type { PageServerLoad } from './$types'

const verdicts = ['good', 'bad', 'neutral'] as const

export const load: PageServerLoad = async ({ url }) => {
  const query = url.searchParams.get('query')?.trim() ?? ''
  if (!query) return { query, news: null, only: null, refusal: null }

  const { data, refusal } = await attempt(api.GET('/news', { params: { query: { query } } }))
  if (refusal) return { query, news: null, only: null, refusal: refusal.message }

  const only = verdicts.find((verdict) => verdict === url.searchParams.get('verdict')) ?? null
  const items = only ? data.items.filter((item) => item.verdict === only) : data.items
  return { query, news: { ...data, items, total: data.items.length }, only, refusal: null }
}
