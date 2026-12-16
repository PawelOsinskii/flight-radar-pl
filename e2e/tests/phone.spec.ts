import { expect, test } from './setup'

for (const tab of ['Explore', 'One day', 'Trip', 'Route prices', 'Fly to a match']) {
  test(`on a phone "${tab}" fits the screen width`, async ({ page }) => {
    await page.goto('/')
    await page.getByRole('tab', { name: new RegExp(tab) }).click()
    if (tab === 'One day') {
      await page.getByLabel('Departure date').fill('2027-01-16')
      await expect(page.getByRole('list', { name: 'Flights' }).locator('li').first()).toBeVisible()
    }
    if (tab === 'Fly to a match') {
      await page.getByLabel('Team country').selectOption({ label: 'Italy' })
      await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
      await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Internazionale – Juventus/ }).click()
      await expect(page.getByRole('region', { name: 'Straight to the city' })).toBeVisible()
    }
    await page.waitForTimeout(500)
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
    expect(overflow).toBeLessThanOrEqual(1)
  })
}
