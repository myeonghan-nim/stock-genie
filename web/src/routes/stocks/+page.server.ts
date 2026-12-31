import { resolve } from '$app/paths'
import { api, read } from '#lib/server/api.js'
import { redirect } from '@sveltejs/kit'
import type { PageServerLoad } from './$types'

export const load: PageServerLoad = async ({ url }) => {
  const markets = await read(api.GET('/markets'))
  const market = url.searchParams.get('market')
  if (!market) {
    // An empty database has no market to show; the page says so.
    if (!markets[0]) return { markets, list: null }
    redirect(307, `${resolve('/stocks')}?market=${encodeURIComponent(markets[0].name)}`)
  }
  return { markets, list: await read(api.GET('/stocks', { params: { query: { market } } })) }
}
