import { resolve } from '$app/paths'
import { api } from '#lib/server/api.js'
import { attemptAsMe, readAsMe } from '#lib/server/session.js'
import { fail, redirect } from '@sveltejs/kit'
import type { Actions, PageServerLoad } from './$types'

export const load: PageServerLoad = async (event) => ({
  portfolios: await readAsMe(event, (headers) => api.GET('/portfolios', { headers })),
})

export const actions: Actions = {
  default: async (event) => {
    const name = String((await event.request.formData()).get('name') ?? '')
    const { data, refusal } = await attemptAsMe(event, (headers) => api.POST('/portfolios', { headers, body: { name } }))
    if (refusal) return fail(refusal.status, { name, message: refusal.message })
    redirect(303, resolve('/portfolios/[id]', { id: String(data.id) }))
  },
}
