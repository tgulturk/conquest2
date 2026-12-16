import { expect, test, type APIRequestContext, type Page } from '@playwright/test'
import { tr } from '../src/i18n/tr.ts'
import { sql } from './stack.ts'

const mail = 'http://localhost:8026/api/v1'
const password = 'E2e-parola-1234'

/** Each run uses new accounts, so the database never needs to be emptied. */
const newName = (prefix: string) => `${prefix}${Date.now().toString(36)}`

/** The link in the confirmation e-mail, which the outbox sends after the registration. */
async function confirmationLink(request: APIRequestContext, address: string): Promise<string> {
  let link = ''
  await expect
    .poll(async () => {
      const found = await (await request.get(`${mail}/search`, { params: { query: `to:${address}` } })).json()
      if (!found.messages?.length) return ''
      const message = await (await request.get(`${mail}/message/${found.messages[0].ID}`)).json()
      link = /https:\/\/\S+/.exec(message.Text)?.[0] ?? ''
      return link
    })
    .not.toBe('')
  return link
}

async function signUp(page: Page, userName: string) {
  const email = `${userName}@example.test`
  await page.goto('/kayit')
  await page.getByLabel(tr.userName).fill(userName)
  await page.getByLabel(tr.email).fill(email)
  await page.getByLabel(tr.password).fill(password)
  await page.getByRole('button', { name: tr.register }).click()
  await expect(page.getByRole('status')).toHaveText(tr.registered)

  // The link carries Email:PublicUrl, so opening it checks that setting too.
  await page.goto(await confirmationLink(page.request, email))
  await expect(page.getByRole('status')).toHaveText(tr.emailConfirmed)

  await page.getByRole('link', { name: tr.backToLogin }).click()
  await page.getByLabel(tr.userNameOrEmail).fill(userName)
  await page.getByLabel(tr.password).fill(password)
  await page.getByRole('button', { name: tr.login }).click()
  await expect(page.getByRole('button', { name: tr.settings, exact: true })).toBeVisible()
}

/** Opens a building from the picture of the village. */
const enter = (page: Page, building: number) =>
  page.getByRole('button', { name: new RegExp(`^${tr.buildingNames[building]} \\d+$`) }).click()

/** Closes any window and opens a page from its button on the village screen. */
const openPage = async (page: Page, name: string) => {
  await page.keyboard.press('Escape')
  // The button's name ends with the unread count, if there is one.
  await page.getByRole('button', { name: new RegExp(`^${name}( \\(\\d+\\))?$`) }).click()
}

const villageOf = (userName: string) =>
  `"Villages" where "OwnerId" = (select "Id" from "AspNetUsers" where "UserName" = '${userName}')`

test('a new player confirms the address, signs in and builds', async ({ page, context }) => {
  // Server messages on the hub (SignalR type 1). The countdown alone would also refresh the screen,
  // so only this shows that the hub works behind the proxy.
  let pushed = 0
  page.on('websocket', (socket) =>
    socket.on('framereceived', ({ payload }) => {
      if (String(payload).includes('"type":1,')) pushed++
    }),
  )

  await signUp(page, newName('insaat'))

  const cookie = (await context.cookies()).find((c) => c.name === 'conquest_auth')
  expect(cookie?.secure).toBe(true)

  const woodcutter = `${tr.buildingNames[2]} · ${tr.level} 2`
  await expect(page.getByText(woodcutter)).toBeHidden()
  await enter(page, 1)
  await page.getByRole('button', { name: `${tr.buildingNames[2]}: ${tr.upgrade}` }).click()

  // No reload.
  await expect(page.getByText(woodcutter)).toBeVisible()
  await expect(page.getByRole('dialog').getByText(tr.queueEmpty)).toBeVisible()
  await expect.poll(() => pushed).toBeGreaterThan(0)
})

test('one player attacks another and both get a report', async ({ page, browser }) => {
  const attacker = newName('saldiran')
  const defender = newName('savunan')
  const other = await (await browser.newContext()).newPage()
  await signUp(page, attacker)
  await signUp(other, defender)

  // Training them would need a barracks first; the units are put in the village directly.
  sql(`update "Villages" set "Units" = '{0,0,20,0,0,0,0,0,0}' where "Id" in (select "Id" from ${villageOf(attacker)})`)
  const [x, y] = sql(`select "X", "Y" from ${villageOf(defender)}`).split('|')

  await page.reload()
  await enter(page, 6)
  await page.getByRole('button', { name: tr.attack, exact: true }).click()
  const form = page.locator('form', { has: page.getByLabel(`${tr.unitNames[3]} (20)`) })
  await form.getByLabel('X').fill(x)
  await form.getByLabel('Y').fill(y)
  await form.getByLabel(`${tr.unitNames[3]} (20)`).fill('20')
  await form.getByRole('button', { name: tr.send }).click()

  await openPage(page, tr.reports)
  await expect(page.getByText(tr.attackerWon)).toBeVisible()

  await openPage(other, tr.reports)
  await other.getByRole('button', { name: tr.reportTabs.defence }).click()
  await expect(other.getByText(tr.attackerWon)).toBeVisible()
  await other.context().close()
})

test('the map draws', async ({ page }) => {
  await signUp(page, newName('harita'))
  await page.getByRole('button', { name: tr.map, exact: true }).click()
  await expect(page.locator('.map canvas')).toBeVisible()
  await expect(page.getByRole('button', { name: tr.zoomIn })).toBeVisible()
})
