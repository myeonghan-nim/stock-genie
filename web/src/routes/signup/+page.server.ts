import { skipWhenLoggedIn, submitAccount } from '#lib/server/account.js'
import type { Actions, PageServerLoad } from './$types'

export const load: PageServerLoad = skipWhenLoggedIn

export const actions: Actions = { default: submitAccount('/auth/signup') }
