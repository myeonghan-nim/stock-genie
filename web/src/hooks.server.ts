import { hasSession } from '#lib/server/session.js'
import type { Handle } from '@sveltejs/kit/hooks'

export const handle: Handle = async ({ event, resolve }) => {
  const personal = hasSession(event.cookies)
  const response = await resolve(event)
  // Otherwise the back button would show a portfolio again after logging out.
  if (personal) response.headers.set('cache-control', 'private, no-store')
  return response
}
