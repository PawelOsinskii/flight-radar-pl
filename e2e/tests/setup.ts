import { test as base, type Page } from '@playwright/test'

/** No internet: map tiles and flag pictures are blocked (the map draws arcs and pins without a background, flags fall back to the country code). */
export const test = base.extend({
  page: async ({ page }, use) => {
    await page.route(/tile\.openstreetmap\.org|flagcdn\.com/, r => r.abort())
    await page.addInitScript(() => {
      if (!localStorage.getItem('origin2')) localStorage.setItem('origin2', JSON.stringify({ code: 'WAW', only: false }))
    })
    await use(page)
  },
})
/** The page on Explore, direct flights (it opens on "Fly to a match"). */
export async function explore(page: Page) {
  await page.goto('/')
  await page.getByRole('tab', { name: /Explore|Odkrywaj/ }).click()
  await direct(page)
}
/** Explore opens on the cheapest countries; the list of direct flights is the second button. */
export const direct = (page: Page) => page.getByRole('button', { name: /^(Direct flights|Loty bezpośrednie)$/ }).click()
/** The less used settings of the match search are folded away. */
export async function options(page: Page) {
  const box = page.locator('details.more-options')
  if (!(await box.evaluate(e => (e as HTMLDetailsElement).open))) await box.locator('summary').click()
}
export { expect } from '@playwright/test'
