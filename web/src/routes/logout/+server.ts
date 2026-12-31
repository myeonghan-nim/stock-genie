import { resolve } from '$app/paths'
import { logOut } from '#lib/server/session.js'
import { redirect } from '@sveltejs/kit'
import type { RequestHandler } from './$types'

export const POST: RequestHandler = ({ cookies, url }) => {
  logOut({ cookies, url })
  redirect(303, resolve('/'))
}
