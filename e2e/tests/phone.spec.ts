import { expect, test } from './setup'

for (const tab of ['Where from here', 'On a chosen day', 'Weekend', 'Route prices']) {
  test(`on a phone "${tab}" fits the screen width`, async ({ page }) => {
    await page.goto('/')
    await page.getByRole('tab', { name: tab }).click()
    if (tab === 'On a chosen day') {
      await page.getByLabel('Departure date').fill('2027-01-16')
      await expect(page.getByRole('list', { name: 'Flights' }).locator('li').first()).toBeVisible()
    }
    await page.waitForTimeout(500)
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
    expect(overflow).toBeLessThanOrEqual(1)
  })
}
