import { expect, test } from './setup'

test('a club is found by typing, without accents and without its country', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Find a club').fill('atletico mad')
  await page.getByRole('option', { name: /Atl.tico/ }).first().click()
  await expect(page.getByRole('region', { name: 'Fixtures' })).toContainText(/Atl.tico/)
  await expect(page.getByLabel('Team country')).toHaveValue('ES')
})

test('the total of a trip says it covers flights only', async ({ page }) => {
  await page.goto('/')
  await page.getByLabel('Find a club').fill('inter milan')
  await page.keyboard.press('Enter')
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Juventus/ }).click()
  await expect(page.getByRole('region', { name: 'Best option' })).toContainText('Flights only, 1 person')
})

test('about and privacy opens from the footer in both languages', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('link', { name: 'About and privacy' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('About and privacy')
  await page.getByRole('link', { name: 'Polski' }).click()
  await expect(page.getByRole('heading', { level: 1 })).toHaveText('Informacje i prywatność')
})

test('the place you fly from is the same on every tab', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('combobox', { name: 'Fly out of' }).selectOption('GB')
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect(page.getByRole('combobox', { name: 'Flying from' })).toHaveValue(/Stansted|London/)
  // and the other way round
  await page.getByRole('combobox', { name: 'Flying from' }).fill('Krakow')
  await page.getByRole('option', { name: /KRK/ }).first().click()
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await expect(page.getByRole('combobox', { name: 'Fly out of' })).toHaveValue('PL')
})
