import { expect, test } from './setup'

test('where from here: destinations from both Warsaw airports on the map and list, country filter, go to prices', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByText('Demo mode')).toBeVisible()
  await expect(page.getByLabel('Flying from')).toHaveValue(/Warsaw/)
  await expect(page.locator('.summary')).toContainText('direct from WAW + WMI')
  await expect(page.locator('.map .leaflet-interactive').first()).toBeAttached()

  await page.getByLabel('Country').selectOption('ES')
  const bcn = page.locator('.dests li', { hasText: 'BCN' })
  await expect(bcn).toContainText('Barcelona')
  await expect(bcn).toContainText('Ryanair from WMI')
  await expect(bcn).toContainText('Wizz Air from WAW')
  await expect(page.locator('.dests li', { hasText: 'Dublin' })).toHaveCount(0)

  await bcn.getByRole('button', { name: 'Prices →' }).click()
  await expect(page.getByRole('tab', { name: /Route prices/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByLabel('To')).toHaveValue(/Barcelona/)
})

test('on a chosen day: Ryanair at once, Wizz Air arrives in the background, price rating and link to the airline site', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /On a chosen day/ }).click()
  await page.getByLabel('Departure date').fill('2027-01-16')
  await expect(page.locator('.summary')).toContainText('Saturday 16 January')
  await expect(page.getByRole('status')).toHaveCount(0, { timeout: 30_000 })   // background queue finished

  const fares = page.getByRole('list', { name: 'Flights' }).locator('li')
  await expect(fares).toHaveCount(18)
  await expect(fares.first()).toContainText('Bratislava')
  await expect(fares.first()).toContainText('PLN 67')
  await expect(fares.first().getByRole('link', { name: /ryanair\.com/ })).toHaveAttribute('href', /ryanair\.com\/gb\/en\/trip\/flights\/select\?.*dateOut=2027-01-16.*originIata=WMI.*destinationIata=BTS/)

  const wizz = fares.filter({ hasText: 'Wizz Air' })
  await expect(wizz).toContainText('Barcelona')
  await expect(wizz).toContainText('departures 06:20, 15:05')
  await expect(wizz).toContainText('PLN 469')
  await expect(wizz).toContainText('expensive')
  await expect(wizz.getByRole('link', { name: /wizzair\.com/ })).toHaveAttribute('href', 'https://www.wizzair.com/en-gb/booking/select-flight/WAW/BCN/2027-01-16/null/1/0/0/null')

  await page.getByLabel('Max price (PLN)').fill('100')
  await expect(fares.filter({ hasText: 'Barcelona' })).toHaveCount(0)
})

test('weekend: out Fri/Sat, back Sun/Mon – total price and a return link', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Weekend/ }).click()
  await page.getByRole('button', { name: /15 Jan/ }).click()
  await page.getByLabel('Time there at least').selectOption('6')
  const trips = page.getByRole('list', { name: 'Trips' }).locator('li')
  const bts = trips.filter({ hasText: 'Bratislava' })
  await expect(bts).toContainText('PLN 134')
  await expect(bts).toContainText('return')
  await expect(bts.getByRole('link', { name: /Book return/ })).toHaveAttribute('href', /isReturn=true/)
  await expect(trips.first()).toContainText('Bratislava')   // cheapest on top
})

test('route prices: month calendar both ways with the typical price and flights on a picked day', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await page.getByLabel('To').fill('barcel')
  await page.getByRole('option', { name: /Barcelona/ }).first().click()
  await page.getByLabel('Month').selectOption('2027-01')

  const out = page.getByRole('grid', { name: /Warsaw.*→ Barcelona/ })
  await expect(out.getByRole('gridcell')).toHaveCount(31)
  await expect(page.locator('.stats').first()).toContainText('typically')
  await out.getByRole('gridcell', { name: /16 January/ }).click()
  await expect(page.locator('.card').first().locator('.fares li').first()).toContainText('Wizz Air')

  await expect(page.getByRole('grid', { name: /Barcelona.*→ Warsaw/ })).toBeVisible()
  await page.getByRole('button', { name: /swap/ }).click()
  await expect(page.getByLabel('Flying from')).toHaveValue(/Barcelona/)
})
