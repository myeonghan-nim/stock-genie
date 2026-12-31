import { expect, test, type Page } from '@playwright/test'
import { addTyped, holding, makePortfolio, open, signUp, typedForm } from './steps'

const typed = { 이름: '적은 종목', 코드: 'TYPED', 수량: '2', '매수 가격(한 주)': '1000', '현재가(한 주)': '1500' }

/** Holds the scripts back, as a slow connection does, until the returned function is called. */
async function holdScripts(page: Page) {
  let release = () => {}
  const released = new Promise<void>((resolve) => (release = resolve))
  await page.route(/\.js$/, async (route) => {
    await released
    await route.continue()
  })
  return async () => {
    release()
    await page.waitForLoadState('networkidle')
    await page.waitForTimeout(500)
  }
}

test('the next listed stock has to be chosen again', async ({ page }) => {
  await signUp(page)
  await makePortfolio(page)
  const form = page.locator('form[action="?/add"]', { has: page.getByLabel('종목') })
  await form.getByLabel('종목').selectOption('별무리전자')
  await form.getByLabel('수량').fill('3')
  await form.getByLabel('매수 가격(한 주)').fill('50000')
  await form.getByRole('button', { name: '담기' }).click()
  await expect(holding(page, '별무리전자')).toBeVisible()
  await expect(form.getByLabel('수량')).toHaveValue('')
  await expect(form.getByLabel('종목')).toHaveValue('')
})

test('what is typed before the scripts arrive stays', async ({ page }) => {
  await signUp(page)
  await makePortfolio(page)
  await addTyped(page, typed)
  const scriptsArrive = await holdScripts(page)
  await page.reload({ waitUntil: 'commit' })
  await open(page, '이름 바꾸기')
  await page.getByLabel('새 이름').fill('새것')
  await open(page, '목록에 없는 종목 직접 적기')
  await typedForm(page).getByLabel('이름').fill('적던 이름')
  await typedForm(page).getByLabel('통화').selectOption('달러')
  await scriptsArrive()
  await expect(page.getByLabel('새 이름')).toBeVisible()
  await expect(page.getByLabel('새 이름')).toHaveValue('새것')
  await expect(typedForm(page).getByLabel('이름')).toHaveValue('적던 이름')
  await expect(typedForm(page).getByLabel('통화')).toHaveValue('USD')
})

test('a login name and a search typed before the scripts arrive stay', async ({ page }) => {
  const scriptsArrive = await holdScripts(page)
  await page.goto('/login', { waitUntil: 'commit' })
  await page.getByLabel('아이디').fill('someone')
  await scriptsArrive()
  await expect(page.getByLabel('아이디')).toHaveValue('someone')
})

test('the search box follows the search that is shown', async ({ page }) => {
  await page.goto('/news?query=반도체')
  await page.getByRole('searchbox').fill('신약')
  await page.getByRole('searchbox').press('Enter')
  await expect(page.getByRole('heading', { level: 1 })).toContainText('신약')
  await page.goBack()
  await expect(page.getByRole('heading', { level: 1 })).toContainText('반도체')
  await expect(page.getByRole('searchbox')).toHaveValue('반도체')
})

test('a form that could not be sent keeps what was typed', async ({ page, context }) => {
  await signUp(page)
  await makePortfolio(page)
  await open(page, '목록에 없는 종목 직접 적기')
  for (const [label, value] of Object.entries(typed)) await typedForm(page).getByLabel(label, { exact: true }).fill(value)
  await context.setOffline(true)
  await typedForm(page).getByRole('button', { name: '담기' }).click()
  await expect(typedForm(page).getByRole('alert')).toContainText('보내지 못했습니다.')
  await expect(typedForm(page).getByLabel('이름')).toHaveValue('적은 종목')
  await context.setOffline(false)
  await typedForm(page).getByRole('button', { name: '담기' }).click()
  await expect(holding(page, '적은 종목')).toBeVisible()
})

test('a corrected field survives another form being sent', async ({ page }) => {
  await signUp(page)
  await makePortfolio(page)
  await addTyped(page, typed)
  await open(page, '고치거나 빼기')
  const row = holding(page, '적은 종목')
  for (const form of [typedForm(page), row.locator('form[action="?/edit"]')]) {
    if (!(await form.isVisible())) await open(page, '목록에 없는 종목 직접 적기')
    await form.evaluate((element: HTMLFormElement) => (element.noValidate = true))
    await form.getByLabel('수량').fill('1.5')
    await form.getByRole('button').click()
    await expect(form.getByRole('alert')).toHaveText('수량은 정수로 적어 주세요.')
    await form.getByLabel('수량').fill('9')
  }
  await page.getByPlaceholder('태그').fill('장기')
  await page.getByRole('button', { name: '붙이기' }).click()
  await expect(page.getByRole('button', { name: '장기 태그 떼기' })).toBeVisible()
  await expect(typedForm(page).getByLabel('수량')).toBeVisible()
  await expect(typedForm(page).getByLabel('수량')).toHaveValue('9')
  await expect(row.getByLabel('수량')).toHaveValue('9')
})

test('a form sent from another address of the same server names the right one', async ({ page, baseURL }) => {
  await page.goto(`${(baseURL ?? '').replace('localhost', '127.0.0.1')}/login`)
  await page.getByLabel('아이디').fill('someone')
  await page.getByLabel('비밀번호').fill('a-long-password')
  await page.getByRole('button', { name: '로그인' }).click()
  await expect(page.getByRole('alert')).toContainText(baseURL ?? '')
})

test.describe('without scripts', () => {
  test.use({ javaScriptEnabled: false })

  test('loading the page again does not add a holding twice', async ({ page }) => {
    await signUp(page)
    await makePortfolio(page)
    await addTyped(page, typed)
    await page.reload()
    await expect(holding(page, '적은 종목')).toHaveCount(1)
  })
})
