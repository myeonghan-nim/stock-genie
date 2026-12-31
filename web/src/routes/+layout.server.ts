import { api } from '#lib/server/api.js'
import { attempt, bearer, hasSession, logOut } from '#lib/server/session.js'
import type { LayoutServerLoad } from './$types'

export const load: LayoutServerLoad = async ({ cookies, url }) => {
  if (!hasSession(cookies)) return { username: null }
  const { data, refusal } = await attempt(api.GET('/me', { headers: bearer(cookies) }))
  if (refusal?.status === 401) logOut({ cookies, url })
  return { username: data?.username ?? null }
}
