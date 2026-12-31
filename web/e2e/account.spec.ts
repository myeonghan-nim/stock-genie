import { expect, test } from '@playwright/test'
import { fillAccount, makePortfolio, newName, signUp } from './steps'

test('the login cookie is out of reach of scripts and other sites', async ({ page, context }) => {
  await signUp(page)
  expect(await context.cookies()).toEqual([
    // The checks run on plain http, where a cookie marked secure would not arrive.
    expect.objectContaining({ name: 'session', httpOnly: true, sameSite: 'Lax', secure: false }),
  ])
})

test('a wrong password says so and keeps the name', async ({ page }) => {
  const username = newName()
  await page.goto('/login')
  await fillAccount(page, '로그인', username)
  await expect(page.getByRole('alert')).toHaveText('아이디나 비밀번호가 맞지 않습니다.')
  await expect(page.getByLabel('아이디')).toHaveValue(username)
})

test('logging out closes the portfolios, also for the back button', async ({ page }) => {
  await signUp(page)
  await makePortfolio(page)
  const address = page.url()
  // Only a page that was loaded whole can be left in the browser's cache.
  await page.reload()
  await page.getByRole('button', { name: '로그아웃' }).click()
  await expect(page.getByRole('link', { name: '로그인' })).toBeVisible()
  await page.goBack()
  await expect(page).toHaveURL(/\/login\?next=/)
  await page.goto(address)
  await expect(page).toHaveURL(/\/login\?next=/)
})

test('a form sent with a token that is no longer valid leads through the login and back', async ({ page, context, baseURL }) => {
  const username = await signUp(page)
  await makePortfolio(page)
  const address = page.url()
  await context.addCookies([{ name: 'session', value: 'no-longer-valid', url: baseURL ?? '' }])
  await page.getByPlaceholder('태그').fill('장기')
  await page.getByRole('button', { name: '붙이기' }).click()
  await expect(page).toHaveURL(/\/login\?next=/)
  await fillAccount(page, '로그인', username)
  await expect(page).toHaveURL(address)
})

test('the header does not name someone whose login has ended', async ({ page, context }) => {
  const username = await signUp(page)
  await page.getByRole('link', { name: '종목' }).click()
  await expect(page.getByRole('banner')).toContainText(username)
  await context.clearCookies()
  await page.getByRole('link', { name: '포트폴리오' }).click()
  await expect(page).toHaveURL(/\/login\?next=/)
  await expect(page.getByRole('banner').getByRole('link', { name: '로그인' })).toBeVisible()
  await expect(page.getByRole('banner')).not.toContainText(username)
})

for (const next of ['//evil.example', '/\\evil.example', 'https://evil.example', '/.//evil.example'])
  test(`logging in does not lead to ${next}`, async ({ page }) => {
    await page.goto(`/signup?next=${encodeURIComponent(next)}`)
    await fillAccount(page, '가입하기', newName())
    await expect(page).toHaveURL('/portfolios')
  })

test.describe('without scripts', () => {
  test.use({ javaScriptEnabled: false })

  test('signing up, making a portfolio and deleting it work', async ({ page }) => {
    await signUp(page)
    await makePortfolio(page)
    await page.locator('summary', { hasText: '포트폴리오 지우기' }).click()
    await page.getByRole('button', { name: '포트폴리오 지우기' }).click()
    await expect(page).toHaveURL('/portfolios')
    await expect(page.getByText('아직 없습니다.')).toBeVisible()
  })
})
