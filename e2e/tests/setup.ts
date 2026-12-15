import { test as base } from '@playwright/test'

/** No internet: OpenStreetMap tiles are blocked (the map draws arcs and pins without a background). */
export const test = base.extend({
  page: async ({ page }, use) => {
    await page.route(/tile\.openstreetmap\.org/, r => r.abort())
    await page.addInitScript(() => localStorage.setItem('origin', 'WAW'))
    await use(page)
  },
})
export { expect } from '@playwright/test'
