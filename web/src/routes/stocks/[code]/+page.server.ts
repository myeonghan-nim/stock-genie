import { api, read } from '#lib/server/api.js'
import type { PageServerLoad } from './$types'

export const load: PageServerLoad = async ({ params }) => {
  const path = { params: { path: { code: params.code } } }
  const [stock, chart] = await Promise.all([
    read(api.GET('/stocks/{code}', path)),
    read(api.GET('/stocks/{code}/chart', path)),
  ])
  return { stock, chart }
}
