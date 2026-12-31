import { expect, type Page } from '@playwright/test'
import { randomUUID } from 'node:crypto'

export const PASSWORD = 'a-long-password'

/** Every check makes its own person, so the checks can run side by side on one database. */
export const newName = () => `e2e_${randomUUID().slice(0, 8)}`

export async function fillAccount(page: Page, button: '로그인' | '가입하기', username: string, password = PASSWORD) {
  await page.getByLabel('아이디').fill(username)
  await page.getByLabel('비밀번호').fill(password)
  await page.getByRole('button', { name: button }).click()
}

export async function signUp(page: Page) {
  const username = newName()
  await page.goto('/signup')
  await fillAccount(page, '가입하기', username)
  await expect(page).toHaveURL('/portfolios')
  return username
}

export async function makePortfolio(page: Page, name = '은퇴 준비') {
  await page.goto('/portfolios')
  await page.getByLabel('새 포트폴리오 이름').fill(name)
  await page.getByRole('button', { name: '만들기' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toHaveText(name)
}

export const typedForm = (page: Page) => page.locator('form[action="?/add"]', { has: page.getByLabel('현재가(한 주)') })

export async function addTyped(page: Page, fields: Record<string, string>, choices: Record<string, string> = {}) {
  await open(page, '목록에 없는 종목 직접 적기')
  const form = typedForm(page)
  for (const [label, value] of Object.entries(fields)) await form.getByLabel(label, { exact: true }).fill(value)
  for (const [label, value] of Object.entries(choices)) await form.getByLabel(label).selectOption(value)
  await form.getByRole('button', { name: '담기' }).click()
  await expect(holding(page, fields['이름'] ?? '')).toBeVisible()
}

export const holding = (page: Page, name: string) => page.getByRole('listitem').filter({ has: page.getByText(name, { exact: true }) })

export const amount = (page: Page, label: string) =>
  page.getByRole('heading', { name: '평가 금액', exact: true }).locator('..').getByRole('definition').nth(['매수 금액', '손익', '수익률'].indexOf(label))

/** Opens a folded part of the page unless it is open already. */
export async function open(page: Page, title: string) {
  const details = page.locator('details', { has: page.locator('summary').getByText(title, { exact: true }) }).last()
  if ((await details.getAttribute('open')) === null) await details.locator('summary').first().click()
}
