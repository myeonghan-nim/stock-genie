import { API_URL } from '$app/env/private'
import { error } from '@sveltejs/kit'
import createClient from 'openapi-fetch'
import type { components, paths } from './schema.js'

export type Schemas = components['schemas']

const PATIENCE_MS = 10_000

export const api = createClient<paths>({
  baseUrl: API_URL,
  fetch: (request) => fetch(request, { signal: AbortSignal.timeout(PATIENCE_MS) }),
})

export type Answer<T> = { data?: T; error?: Schemas['ErrorResponse']; response: Response }

export const UNREACHABLE = '시세를 주는 서버에 연결할 수 없습니다. 잠시 뒤 다시 열어 주세요.'

/** What the API said about a refusal. A server in front of its code may refuse without a body. */
export const reason = (answer: Answer<unknown>) => answer.error?.error?.message ?? '서버가 요청을 받지 않았습니다.'

/** fetch reports a failed connection as a TypeError. Anything else, such as a redirect, is not about the connection. */
export const isUnreachable = (cause: unknown) =>
  cause instanceof TypeError || (cause instanceof DOMException && cause.name === 'TimeoutError')

/** Waits for the API and turns a server that cannot be reached into an error page that says so. */
async function ask<T>(answer: Promise<Answer<T>>): Promise<Answer<T>> {
  try {
    return await answer
  } catch (cause) {
    if (!isUnreachable(cause)) throw cause
    console.error('API request failed', cause)
    error(503, UNREACHABLE)
  }
}

/** For pages that cannot be shown without the answer: a refusal becomes the error page. */
export async function read<T>(answer: Promise<Answer<T>>): Promise<T> {
  const settled = await ask(answer)
  if (!settled.response.ok) error(settled.response.status, reason(settled))
  return settled.data as T
}
