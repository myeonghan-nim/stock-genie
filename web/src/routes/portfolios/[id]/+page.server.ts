import { resolve } from '$app/paths'
import { api, read } from '#lib/server/api.js'
import { readHolding, type HoldingValues } from '#lib/server/holding.js'
import { attemptAsMe, readAsMe, type Refusal } from '#lib/server/session.js'
import { error, fail, redirect } from '@sveltejs/kit'
import type { Actions, PageServerLoad, RequestEvent } from './$types'

function idOf(text: string) {
  if (!/^\d{1,9}$/.test(text)) error(404, '찾을 수 없습니다.')
  return { params: { path: { id: Number(text) } } }
}

export const load: PageServerLoad = async (event) => {
  const portfolio = await readAsMe(event, (headers) => api.GET('/portfolios/{id}', { headers, ...idOf(event.params.id) }))
  const markets = await read(api.GET('/markets'))
  const lists = await Promise.all(
    markets.map(({ name }) => read(api.GET('/stocks', { params: { query: { market: name } } }))),
  )
  return {
    portfolio,
    markets: lists.map(({ market, currency, stocks }) => ({
      market,
      currency,
      stocks: stocks.map(({ code, name }) => ({ code, name })),
    })),
  }
}

/** @param at which of the page's many forms was sent, so that the message appears next to it */
const failure = (at: string, { status, message }: Refusal, values: HoldingValues & { tag?: string } = {}) =>
  fail(status, { at, message, values })

const field = async (event: RequestEvent, name: string) => String((await event.request.formData()).get(name) ?? '').trim()

/** Without scripts the answer to a form is a page, and loading that page again would send the form again. */
function shown({ request, url }: RequestEvent) {
  if (!request.headers.has('x-sveltekit-action')) redirect(303, url.pathname)
}

/** Such a tag would vanish from the address: removing ".." would ask the API to delete the portfolio itself. */
const isAddressStep = (tag: string) => tag === '.' || tag === '..'

export const actions: Actions = {
  rename: async (event) => {
    const name = await field(event, 'name')
    const { refusal } = await attemptAsMe(event, (headers) =>
      api.PATCH('/portfolios/{id}', { headers, ...idOf(event.params.id), body: { name } }),
    )
    if (refusal) return failure('rename', refusal, { name })
    shown(event)
  },

  delete: async (event) => {
    const { refusal } = await attemptAsMe(event, (headers) =>
      api.DELETE('/portfolios/{id}', { headers, ...idOf(event.params.id) }),
    )
    if (refusal) return failure('delete', refusal)
    redirect(303, resolve('/portfolios'))
  },

  tag: async (event) => {
    const tag = await field(event, 'tag')
    if (tag === '' || isAddressStep(tag)) return failure('tag', { status: 422, message: '태그로 쓸 수 없는 말입니다.' }, { tag })
    const { refusal } = await attemptAsMe(event, (headers) =>
      api.PUT('/portfolios/{id}/tags/{name}', { headers, params: { path: { ...idOf(event.params.id).params.path, name: tag } } }),
    )
    if (refusal) return failure('tag', refusal, { tag })
    shown(event)
  },

  untag: async (event) => {
    const tag = await field(event, 'tag')
    if (tag === '' || isAddressStep(tag)) return failure('tag', { status: 422, message: '없는 태그입니다.' })
    const { refusal } = await attemptAsMe(event, (headers) =>
      api.DELETE('/portfolios/{id}/tags/{name}', { headers, params: { path: { ...idOf(event.params.id).params.path, name: tag } } }),
    )
    if (refusal) return failure('tag', refusal)
    shown(event)
  },

  add: async (event) => {
    const form = await event.request.formData()
    const at = form.get('kind') === 'typed' ? 'add-typed' : 'add-listed'
    const { body, message, values } = readHolding(form)
    if (!body) return failure(at, { status: 422, message: message ?? '' }, values)
    const { refusal } = await attemptAsMe(event, (headers) =>
      api.POST('/portfolios/{id}/holdings', { headers, ...idOf(event.params.id), body }),
    )
    if (refusal) return failure(at, refusal, values)
    shown(event)
  },

  edit: async (event) => {
    const form = await event.request.formData()
    const id = String(form.get('id'))
    const { body, message, values } = readHolding(form)
    if (!body) return failure(`edit-${id}`, { status: 422, message: message ?? '' }, values)
    const { refusal } = await attemptAsMe(event, (headers) => api.PUT('/holdings/{id}', { headers, ...idOf(id), body }))
    if (refusal) return failure(`edit-${id}`, refusal, values)
    shown(event)
  },

  remove: async (event) => {
    const id = await field(event, 'id')
    const { refusal } = await attemptAsMe(event, (headers) => api.DELETE('/holdings/{id}', { headers, ...idOf(id) }))
    if (refusal) return failure(`edit-${id}`, refusal)
    shown(event)
  },
}
