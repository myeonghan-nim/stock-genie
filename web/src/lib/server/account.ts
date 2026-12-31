import { resolve } from '$app/paths'
import { fail, redirect, type RequestEvent } from '@sveltejs/kit'
import { api } from './api.js'
import { safeNext } from './next.js'
import { attempt, logIn } from './session.js'

const nextOf = (url: URL) => safeNext(url.searchParams.get('next'), resolve('/portfolios'))

/** Someone who is logged in has nothing to do on these pages. */
export async function skipWhenLoggedIn({ parent, url }: { parent: () => Promise<{ username: string | null }>; url: URL }) {
  if ((await parent()).username) redirect(303, nextOf(url))
}

export const submitAccount = (path: '/auth/login' | '/auth/signup') => async (event: RequestEvent) => {
  const form = await event.request.formData()
  const username = String(form.get('username') ?? '')
  const password = String(form.get('password') ?? '')

  const { data, refusal } = await attempt(api.POST(path, { body: { username, password } }))
  if (refusal) return fail(refusal.status, { username, message: refusal.message })
  logIn(event, data.token)
  redirect(303, nextOf(event.url))
}
