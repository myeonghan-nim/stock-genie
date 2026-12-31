import { expect, test } from '@playwright/test'
import { addTyped, amount, holding, makePortfolio, open, signUp, typedForm } from './steps'

const bond = { 이름: '적은 종목', 코드: 'TYPED', 수량: '2', '매수 가격(한 주)': '1000', '현재가(한 주)': '1500' }

test.beforeEach(async ({ page }) => {
  await signUp(page)
  await makePortfolio(page)
})

test('a listed stock and a typed-in one give totals and shares', async ({ page }) => {
  await expect(page.getByText('통화별 비중')).toBeHidden()
  const listed = page.locator('form[action="?/add"]', { has: page.getByLabel('종목') })
  await listed.getByLabel('종목').selectOption('별무리전자')
  await listed.getByLabel('수량').fill('3')
  await listed.getByLabel('매수 가격(한 주)').fill('50000')
  await listed.getByRole('button', { name: '담기' }).click()
  await expect(amount(page, '매수 금액')).toHaveText('150,000원')
  await expect(page.getByText('원 100.0%')).toBeVisible()

  await addTyped(page, bond, { 통화: '달러', 상품: '파생상품' })
  await expect(page.getByText('원 100.0%')).toBeHidden()
  await expect(page.getByText(/^달러 [\d.]+%$/)).toBeVisible()
  await expect(page.getByText(/^파생상품 [\d.]+%$/)).toBeVisible()
  await expect(page.locator('canvas').first()).toBeVisible()
  await expect(page.getByText('환율이 변해 생긴 손익은 넣지 않았습니다.')).toBeVisible()
})

test('changing and removing holdings changes the totals', async ({ page }) => {
  await addTyped(page, bond)
  await expect(amount(page, '손익')).toHaveText('+1,000원')
  await expect(amount(page, '수익률')).toHaveText('▲ 50.00%')

  const row = holding(page, '적은 종목')
  for (const [quantity, bought] of [['4', '4,000원'], ['5', '5,000원']] as const) {
    await open(page, '고치거나 빼기')
    // The other fields must still hold the holding the second time.
    await expect(row.getByLabel('이름')).toHaveValue('적은 종목')
    await row.getByLabel('수량').fill(quantity)
    await row.getByRole('button', { name: '고치기' }).click()
    await expect(amount(page, '매수 금액')).toHaveText(bought)
    await expect(row.getByLabel('수량')).toBeHidden()
  }

  await open(page, '고치거나 빼기')
  await open(page, '적은 종목 빼기')
  await row.getByRole('button', { name: '적은 종목 빼기' }).click()
  await expect(page.getByText('아직 담은 종목이 없습니다')).toBeVisible()
})

test('a refused holding keeps what was typed', async ({ page }) => {
  await addTyped(page, bond)
  await open(page, '목록에 없는 종목 직접 적기')
  const form = typedForm(page)
  // The browser would stop this one, so the check asks what the server does.
  await form.evaluate((element: HTMLFormElement) => (element.noValidate = true))
  await form.getByLabel('이름').fill('이름은 남는다')
  await form.getByLabel('수량').fill('1.5')
  await form.getByRole('button', { name: '담기' }).click()
  await expect(form.getByRole('alert')).toHaveText('수량은 정수로 적어 주세요.')
  await expect(form.getByLabel('이름')).toHaveValue('이름은 남는다')
})

test('another account cannot open the portfolio', async ({ page, browser }) => {
  const other = await (await browser.newContext()).newPage()
  await signUp(other)
  const response = await other.goto(page.url())
  expect(response?.status()).toBe(404)
  await expect(other.getByText('은퇴 준비')).toBeHidden()
  await other.context().close()
})

test('markup in names is shown as it was typed', async ({ page }) => {
  const name = `<script>alert('1')</script> "따옴표"`
  await open(page, '이름 바꾸기')
  await page.getByLabel('새 이름').fill(name)
  await page.getByRole('button', { name: '바꾸기' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(name)
  await addTyped(page, { ...bond, 이름: `<b>"굵게"</b>` })
})

test('tags can be added and removed', async ({ page }) => {
  for (const tag of ['장기', '50% & 절반?']) {
    await page.getByPlaceholder('태그').fill(tag)
    await page.getByRole('button', { name: '붙이기' }).click()
    await page.getByRole('button', { name: `${tag} 태그 떼기` }).click()
    await expect(page.getByRole('button', { name: `${tag} 태그 떼기` })).toBeHidden()
  }
})

for (const action of ['tag', 'untag'])
  for (const tag of ['.', '..', ' .. '])
    test(`"${tag}" sent to ${action} is refused and the portfolio stays`, async ({ page, baseURL }) => {
      const address = page.url()
      const response = await page.request.post(`${address}?/${action}`, { form: { tag }, headers: { origin: baseURL ?? '' } })
      expect(response.status()).toBe(422)
      await page.goto(address)
      await expect(page.getByRole('heading', { level: 1 })).toHaveText('은퇴 준비')
    })

test('small prices are not shown as zero, and the largest amounts fit a narrow screen', async ({ page }) => {
  await page.setViewportSize({ width: 360, height: 740 })
  await addTyped(page, { ...bond, '매수 가격(한 주)': '0.0315', '현재가(한 주)': '0.0042' }, { 통화: '달러' })
  await expect(holding(page, '적은 종목')).toContainText('$0.0042')
  await addTyped(page, { ...bond, 이름: '가장 큰 것', 수량: '1000000000', '매수 가격(한 주)': '1', '현재가(한 주)': '1000000000' })
  expect(await page.evaluate(() => document.documentElement.scrollWidth)).toBeLessThanOrEqual(360)
})
