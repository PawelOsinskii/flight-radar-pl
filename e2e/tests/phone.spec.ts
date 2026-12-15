import { expect, test } from './setup'

for (const tab of ['Dokąd stąd', 'W wybrany dzień', 'Weekend', 'Ceny trasy']) {
  test(`na telefonie „${tab}” mieści się w szerokości ekranu`, async ({ page }) => {
    await page.goto('/')
    await page.getByRole('tab', { name: tab }).click()
    if (tab === 'W wybrany dzień') {
      await page.getByLabel('Dzień wylotu').fill('2027-01-16')
      await expect(page.getByRole('list', { name: 'Loty' }).locator('li').first()).toBeVisible()
    }
    await page.waitForTimeout(500)
    const overflow = await page.evaluate(() => document.documentElement.scrollWidth - window.innerWidth)
    expect(overflow).toBeLessThanOrEqual(1)
  })
}
