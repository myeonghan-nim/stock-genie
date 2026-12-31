import { defineConfig } from '@playwright/test'

const baseURL = process.env.E2E_BASE_URL ?? 'http://localhost:3000'

/** A second copy of the site whose API does not answer. */
export const cutOff = 'http://localhost:3009'

export default defineConfig({
  testDir: 'e2e',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: process.env.CI ? [['list'], ['html', { open: 'never' }]] : 'list',
  use: { baseURL, locale: 'ko-KR', trace: 'retain-on-failure' },
  webServer: {
    command: 'npm run build && node build',
    url: `${cutOff}/news`,
    env: { API_URL: 'http://127.0.0.1:59999', PORT: '3009', ORIGIN: cutOff },
  },
})
