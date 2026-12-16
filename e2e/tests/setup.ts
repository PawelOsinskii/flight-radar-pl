import { test as base } from '@playwright/test'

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
export { expect } from '@playwright/test'
