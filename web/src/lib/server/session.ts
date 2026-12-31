import { resolve } from '$app/paths'
import { redirect, type Cookies } from '@sveltejs/kit'
import { isUnreachable, read, reason, UNREACHABLE, type Answer } from './api.js'
import { pageOf } from './next.js'

const COOKIE = 'session'

/** How long the API accepts a token. */
const LIFETIME_SECONDS = 12 * 60 * 60

type Visit = { cookies: Cookies; url: URL }

export function logIn({ cookies, url }: Visit, token: string) {
  // The scheme is the one of ORIGIN, so a server behind https gets a cookie that never travels without it.
  cookies.set(COOKIE, token, { httpOnly: true, sameSite: 'lax', secure: url.protocol === 'https:', maxAge: LIFETIME_SECONDS })
}

export const logOut = ({ cookies, url }: Visit) => cookies.delete(COOKIE, { secure: url.protocol === 'https:' })

export const hasSession = (cookies: Cookies) => cookies.get(COOKIE) !== undefined

export const bearer = (cookies: Cookies) => ({ Authorization: `Bearer ${cookies.get(COOKIE)}` })

function toLogin(visit: Visit): never {
  redirect(303, `${resolve('/login')}?next=${encodeURIComponent(pageOf(visit.url))}`)
}

type Call<T> = (headers: { Authorization: string }) => Promise<Answer<T>>

/** Asks as the person who is logged in. Without a token that the API accepts, they log in first and come back. */
async function askAsMe<T>(visit: Visit, call: Call<T>): Promise<Answer<T>> {
  if (!hasSession(visit.cookies)) toLogin(visit)
  const answer = await call(bearer(visit.cookies))
  if (answer.response.status === 401) {
    logOut(visit)
    toLogin(visit)
  }
  return answer
}

export const readAsMe = <T>(visit: Visit, call: Call<T>): Promise<T> => read(askAsMe(visit, call))

export type Refusal = { status: number; message: string }

/** For forms: a refusal comes back as a value, so that the page can keep what was typed. */
export async function attempt<T>(call: Promise<Answer<T>>): Promise<{ data: T; refusal?: never } | { data?: never; refusal: Refusal }> {
  let answer: Answer<T>
  try {
    answer = await call
  } catch (cause) {
    if (!isUnreachable(cause)) throw cause
    console.error('API request failed', cause)
    return { refusal: { status: 503, message: UNREACHABLE } }
  }
  return answer.response.ok
    ? { data: answer.data as T }
    : { refusal: { status: answer.response.status, message: reason(answer) } }
}

export const attemptAsMe = <T>(visit: Visit, call: Call<T>) => attempt(askAsMe(visit, call))
