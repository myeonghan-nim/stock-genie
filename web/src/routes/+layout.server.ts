import { api } from '#lib/server/api.js'
import { attempt, bearer, hasSession, logOut } from '#lib/server/session.js'
import type { LayoutServerLoad } from './$types'

export const load: LayoutServerLoad = async ({ cookies, url }) => {
  // Reading href, unlike origin, makes this run again on every page, so the header notices a login that has ended.
  const address = new URL(url.href).origin
  if (!hasSession(cookies)) return { address, username: null }
  const { data, refusal } = await attempt(api.GET('/me', { headers: bearer(cookies) }))
  if (refusal?.status === 401) logOut({ cookies, url })
  return { address, username: data?.username ?? null }
}
