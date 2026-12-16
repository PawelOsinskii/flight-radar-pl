import { expect, test } from './setup'

for (const tab of ['Explore', 'One day', 'Trip', 'Route prices']) {
  test(`on a phone "${tab}" fits the screen width`, async ({ page }) => {
    await page.goto('/')
    await page.getByRole('tab', { name: new RegExp(tab) }).click()
    if (tab === 'One day') {
      await page.getByLabel('Departure date').fill('2027-01-16')
      await expect(page.getByRole('list', { name: 'Flights' }).locator('li').first()).toBeVisible()
    }
    await page.waitForTimeout(500)
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
    expect(overflow).toBeLessThanOrEqual(1)
  })
}
