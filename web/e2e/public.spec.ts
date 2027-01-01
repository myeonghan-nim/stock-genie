import { expect, test } from '@playwright/test'
import { cutOff } from '../playwright.config'

test('a visitor goes from the stock list to a graph and the comparison with a simple guess', async ({ page }) => {
  await page.goto('/stocks')
  await page.getByRole('link', { name: '별무리전자' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('별무리전자')
  await expect(page.locator('canvas').first()).toBeVisible()
  await expect(page.getByText('“직전 종가 그대로”라는 답')).toBeVisible()
})

test('a news search shows verdicts and the words behind them', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('searchbox').fill('반도체')
  await page.getByRole('searchbox').press('Enter')
  await expect(page).toHaveURL(/\/news\?query=/)
  await expect(page.locator('article').first().getByText(/^(호재|악재|중립)$/)).toBeVisible()
  await expect(page.locator('article mark').first()).toBeVisible()
})

test('markup in a search is shown as it was typed', async ({ page }) => {
  await page.goto(`/news?query=${encodeURIComponent('<script>alert("1")</script>')}`)
  await expect(page.getByRole('heading', { level: 1 })).toContainText('<script>alert("1")</script>')
})

for (const path of ['/stocks', '/stocks/GR01'])
  test(`${path} says why it is empty while the API is away`, async ({ page }) => {
    const response = await page.goto(cutOff + path)
    expect(response?.status()).toBe(503)
    await expect(page.getByText('시세를 주는 서버에 연결할 수 없습니다.')).toBeVisible()
  })

test('a login keeps the name while the API is away', async ({ page }) => {
  await page.goto(`${cutOff}/login`)
  await page.getByLabel('아이디').fill('someone')
  await page.getByLabel('비밀번호').fill('a-long-password')
  await page.getByRole('button', { name: '로그인' }).click()
  await expect(page.getByRole('alert')).toContainText('서버에 연결할 수 없습니다.')
  await expect(page.getByLabel('아이디')).toHaveValue('someone')
})

test('an address that cannot be read is answered in Korean', async ({ page }) => {
  const response = await page.goto('/stocks/%E0%A4%A')
  expect(response?.status()).toBe(400)
  await expect(page.getByRole('main')).toContainText('받을 수 없는 요청입니다.')
  await expect(page.getByRole('main')).not.toContainText('Malformed')
})

test('a search with more news than are shown says so', async ({ page }) => {
  const note = page.getByText('최신 뉴스 100건까지만 찾습니다.')
  await page.goto('/news?query=다')
  await expect(note).toBeVisible()
  await page.goto('/news?query=반도체')
  await expect(note).toBeHidden()
})
