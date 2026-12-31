import { API_URL } from '$app/env/private'
import { error } from '@sveltejs/kit'
import createClient from 'openapi-fetch'
import type { components, paths } from './schema.js'

export type Schemas = components['schemas']

export const api = createClient<paths>({ baseUrl: API_URL })

type Answer<T> = { data?: T; error?: Schemas['ErrorResponse']; response: Response }

/** Waits for the API and turns a server that cannot be reached into an error page that says so. */
export async function ask<T>(answer: Promise<Answer<T>>): Promise<Answer<T>> {
  try {
    return await answer
  } catch (cause) {
    console.error('API request failed', cause)
    error(503, '시세를 주는 서버에 연결할 수 없습니다. 잠시 뒤 다시 열어 주세요.')
  }
}

/** For pages that cannot be shown without the answer: a refusal becomes the error page. */
export async function read<T>(answer: Promise<Answer<T>>): Promise<T> {
  const { data, error: refusal, response } = await ask(answer)
  if (refusal) error(response.status, refusal.error.message)
  return data as T
}
