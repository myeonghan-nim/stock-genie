import { building } from '$app/env'
import { defineEnvVars } from '@sveltejs/kit/env'

export const variables = defineEnvVars({
  API_URL: {
    schema: (value?: string) => {
      if (!value && !building) throw new Error('API_URL is required, for example http://localhost:8080')
      return value ?? ''
    },
  },
})
