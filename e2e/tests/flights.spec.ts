import { expect, test } from './setup'

test('dokąd stąd: kierunki z obu lotnisk Warszawy na mapie i liście, filtr kraju, przejście do cen', async ({ page }) => {
  await page.goto('/')
  await expect(page.getByText('Tryb pokazowy')).toBeVisible()
  await expect(page.getByLabel('Skąd lecę')).toHaveValue(/Warszawa/)
  await expect(page.locator('.summary')).toContainText('bezpośrednio z WAW + WMI')
  await expect(page.locator('.map .leaflet-interactive').first()).toBeAttached()

  await page.getByLabel('Kraj').selectOption('ES')
  const bcn = page.locator('.dests li', { hasText: 'BCN' })
  await expect(bcn).toContainText('Barcelona')
  await expect(bcn).toContainText('Ryanair z WMI')
  await expect(bcn).toContainText('Wizz Air z WAW')
  await expect(page.locator('.dests li', { hasText: 'Dublin' })).toHaveCount(0)

  await bcn.getByRole('button', { name: 'Ceny →' }).click()
  await expect(page.getByRole('tab', { name: /Ceny trasy/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByLabel('Dokąd')).toHaveValue(/Barcelona/)
})

test('w wybrany dzień: Ryanair od razu, Wizz Air dochodzi w tle, ocena ceny i link do strony linii', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /W wybrany dzień/ }).click()
  await page.getByLabel('Dzień wylotu').fill('2027-01-16')
  await expect(page.locator('.summary')).toContainText('sobota, 16 stycznia')
  await expect(page.getByRole('status')).toHaveCount(0, { timeout: 30_000 })   // kolejka w tle skończona

  const fares = page.getByRole('list', { name: 'Loty' }).locator('li')
  await expect(fares).toHaveCount(18)
  await expect(fares.first()).toContainText('Bratysława')
  await expect(fares.first()).toContainText('67 zł')
  await expect(fares.first().getByRole('link', { name: /ryanair\.com/ })).toHaveAttribute('href', /ryanair\.com\/pl\/pl\/trip\/flights\/select\?.*dateOut=2027-01-16.*originIata=WMI.*destinationIata=BTS/)

  const wizz = fares.filter({ hasText: 'Wizz Air' })
  await expect(wizz).toContainText('Barcelona')
  await expect(wizz).toContainText('wyloty 06:20, 15:05')
  await expect(wizz).toContainText('469 zł')
  await expect(wizz).toContainText('drogo')
  await expect(wizz.getByRole('link', { name: /wizzair\.com/ })).toHaveAttribute('href', 'https://www.wizzair.com/pl-pl/booking/select-flight/WAW/BCN/2027-01-16/null/1/0/0/null')

  await page.getByLabel('Najwyżej (zł)').fill('100')
  await expect(fares.filter({ hasText: 'Barcelona' })).toHaveCount(0)
})

test('weekend: tam w pt/sob, powrót w nd/pon – cena razem i link w obie strony', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Weekend/ }).click()
  await page.getByRole('button', { name: /15 sty/ }).click()
  await page.getByLabel('Na miejscu co najmniej').selectOption('6')
  const trips = page.getByRole('list', { name: 'Wyjazdy' }).locator('li')
  const bts = trips.filter({ hasText: 'Bratysława' })
  await expect(bts).toContainText('134 zł')
  await expect(bts).toContainText('w obie strony')
  await expect(bts.getByRole('link', { name: /Kup w obie strony/ })).toHaveAttribute('href', /isReturn=true/)
  await expect(trips.first()).toContainText('Bratysława')   // najtańszy na górze
})

test('ceny trasy: kalendarz miesiąca w obie strony z typową ceną i lotami w wybranym dniu', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Ceny trasy/ }).click()
  await page.getByLabel('Dokąd').fill('barcel')
  await page.getByRole('option', { name: /Barcelona/ }).first().click()
  await page.getByLabel('Miesiąc').selectOption('2027-01')

  const out = page.getByRole('grid', { name: /Warszawa.*→ Barcelona/ })
  await expect(out.getByRole('gridcell')).toHaveCount(31)
  await expect(page.locator('.stats').first()).toContainText('typowo')
  await out.getByRole('gridcell', { name: /16 stycznia/ }).click()
  await expect(page.locator('.card').first().locator('.fares li').first()).toContainText('Wizz Air')

  await expect(page.getByRole('grid', { name: /Barcelona.*→ Warszawa/ })).toBeVisible()
  await page.getByRole('button', { name: /zamień/ }).click()
  await expect(page.getByLabel('Skąd lecę')).toHaveValue(/Barcelona/)
})
