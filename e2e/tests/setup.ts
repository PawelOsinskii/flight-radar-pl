import { test as base } from '@playwright/test'

/** Bez internetu: kafelki mapy z OpenStreetMap są blokowane (mapa rysuje trasy i pinezki bez tła). */
export const test = base.extend({
  page: async ({ page }, use) => {
    await page.route(/tile\.openstreetmap\.org/, r => r.abort())
    await page.addInitScript(() => localStorage.setItem('origin', 'WAW'))
    await use(page)
  },
})
export { expect } from '@playwright/test'
