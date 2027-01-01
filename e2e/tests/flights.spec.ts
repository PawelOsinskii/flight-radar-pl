import { direct, expect, explore, options, test } from './setup'

test('explore: destinations of both Warsaw airports A–Z, continent and country filters, map view, go to prices', async ({ page }) => {
  await explore(page)
  await expect(page.getByText('Demo mode')).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Flying from' })).toHaveValue(/Warsaw – all airports/)
  await expect(page.locator('.summary:visible')).toContainText('direct from WAW + WMI')

  const tiles = page.getByRole('list', { name: 'Destinations' }).locator('li')
  const names = await tiles.locator('.tile-text b').allTextContents()
  expect(names.length).toBeGreaterThan(50)
  expect(names).toEqual([...names].sort((a, b) => a.localeCompare(b, 'en', { sensitivity: 'base' })))

  // a whole continent, then a few countries
  await page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Africa/ }).click()
  await expect(tiles.filter({ hasText: 'Barcelona' })).toHaveCount(0)
  await page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Africa/ }).click()
  await page.getByRole('button', { name: /Countries/ }).click()
  await page.getByRole('dialog', { name: 'Countries' }).getByLabel('Find a country').fill('spa')
  await page.getByRole('dialog', { name: 'Countries' }).getByRole('checkbox').first().check()
  await page.keyboard.press('Escape')
  const bcn = tiles.filter({ hasText: 'Barcelona' })
  await expect(bcn).toContainText('Ryanair')
  await expect(bcn).toContainText('Wizz Air')
  await expect(tiles.filter({ hasText: 'Dublin' })).toHaveCount(0)

  await page.getByRole('group', { name: 'View' }).getByRole('button', { name: /Map/ }).click()
  await expect(page.locator('.map .leaflet-interactive').first()).toBeAttached()
  await page.getByRole('group', { name: 'View' }).getByRole('button', { name: /List/ }).click()

  await bcn.getByRole('button', { name: 'Barcelona – prices' }).click()
  await expect(page.getByRole('tab', { name: /Route prices/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByRole('combobox', { name: 'To' })).toHaveValue(/Barcelona/)
})

test('airport picker: a city or one of its airports, typed search from 3 letters', async ({ page }) => {
  await explore(page)
  const from = page.getByRole('combobox', { name: 'Flying from' })
  await from.click()
  await expect(page.getByRole('option').first()).toBeVisible()            // the list is there before typing
  await from.fill('modl')
  await page.getByRole('option', { name: /Warsaw Modlin/ }).click()
  await expect(from).toHaveValue(/WMI/)
  await expect(page.locator('.summary:visible')).toContainText('direct from WMI')
  await expect(page.locator('.summary:visible')).not.toContainText('WAW')

  await from.click()
  await from.fill('war')
  await page.getByRole('option', { name: /Warsaw – all airports/ }).click()
  await expect(page.locator('.summary:visible')).toContainText('WAW + WMI')
})

test('one day: Ryanair at once, Wizz Air arrives in the background, deal rating and link to the airline site', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.getByLabel('Departure date').fill('2027-01-16')
  await expect(page.locator('.summary:visible')).toContainText('Saturday 16 January')
  await expect(page.getByRole('status')).toHaveCount(0, { timeout: 30_000 })   // background queue finished

  const fares = page.getByRole('list', { name: 'Flights' }).locator('li')
  await expect(fares).toHaveCount(18)
  await expect(fares.first()).toContainText('Bratislava')
  await expect(fares.first()).toContainText('PLN 67')
  await expect(fares.first().getByRole('link', { name: /ryanair\.com/ })).toHaveAttribute('href', /ryanair\.com\/gb\/en\/trip\/flights\/select\?.*dateOut=2027-01-16.*originIata=WMI.*destinationIata=BTS/)

  const wizz = fares.filter({ hasText: 'Wizz Air' })
  await expect(wizz).toContainText('Barcelona')
  await expect(wizz).toContainText('PLN 469')
  await expect(wizz).toContainText('expensive')
  await expect(wizz.getByRole('link', { name: /wizzair\.com/ })).toHaveAttribute('href', 'https://www.wizzair.com/en-gb/booking/select-flight/WAW/BCN/2027-01-16/null/1/0/0/null')

  await page.getByLabel('Max price (PLN)').fill('100')
  await expect(fares.filter({ hasText: 'Barcelona' })).toHaveCount(0)
})

test('trip: a suggested weekend fills the dates, own dates can be typed, total price and a return link', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Weekend & trip/ }).click()
  await page.getByRole('group', { name: 'Suggested weekends' }).getByRole('button', { name: /15 Jan/ }).click()
  await expect(page.getByLabel('Outbound from')).toHaveValue('2027-01-15')
  await expect(page.getByLabel('Return to')).toHaveValue('2027-01-18')
  await page.getByLabel('Time there at least').selectOption('6')

  const trips = page.getByRole('list', { name: 'Trips' }).locator('li')
  const bts = trips.filter({ hasText: 'Bratislava' })
  await expect(bts).toContainText('PLN 134')
  await expect(bts.getByRole('link', { name: /Book return/ })).toHaveAttribute('href', /isReturn=true/)
  await expect(trips.first()).toContainText('PLN 134')   // cheapest on top

  // own dates: out only on Saturday – the Friday departures drop out
  await page.getByLabel('Outbound from').fill('2027-01-16')
  await expect(page.getByRole('group', { name: 'Suggested weekends' }).getByRole('button', { pressed: true })).toHaveCount(0)
  await expect(page.locator('.summary:visible')).toContainText('out Sat 16 Jan')
  await expect(trips.filter({ hasText: 'Fri 15 Jan' })).toHaveCount(0)
})

test('route prices: month calendar both ways, flights on a picked day, and the nearest flight when a month is empty', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await page.getByRole('combobox', { name: 'To' }).fill('barcel')
  await page.getByRole('option', { name: /Barcelona/ }).first().click()
  await page.getByLabel('Month', { exact: true }).selectOption('2027-01')

  const out = page.getByRole('grid', { name: /Warsaw.*→ Barcelona/ })
  await expect(out.getByRole('gridcell')).toHaveCount(31)
  await expect(page.locator('.stats').first()).toContainText('typically')
  await out.getByRole('gridcell', { name: /16 January/ }).click()
  await expect(page.locator('.fare-lines li').first()).toContainText('Wizz Air')
  await expect(page.getByRole('grid', { name: /Barcelona.*→ Warsaw/ })).toBeVisible()

  // month arrows at the top move both calendars
  await page.getByRole('button', { name: 'Next month: February 2027' }).first().click()
  await expect(page.getByLabel('Month', { exact: true })).toHaveValue('2027-02')
  await page.getByRole('button', { name: 'Previous month: January 2027' }).first().click()
  await expect(page.getByLabel('Month', { exact: true })).toHaveValue('2027-01')

  // Lisbon in February: no flights, but Ryanair's first one is shown with a jump to its month
  await page.getByRole('combobox', { name: 'To' }).fill('lisb')
  await page.getByRole('option', { name: /Lisbon/ }).first().click()
  await page.getByLabel('Month', { exact: true }).selectOption('2027-02')
  await expect(page.locator('.next-flight').first()).toContainText('Nearest flight: Sunday 28 March 2027')
  await page.getByRole('button', { name: /Show March 2027/ }).first().click()
  await expect(page.getByLabel('Month', { exact: true })).toHaveValue('2027-03')

  await page.getByRole('button', { name: /swap/ }).click()
  await expect(page.getByRole('combobox', { name: 'Flying from' })).toHaveValue(/Lisbon/)
})

test('explore – cheapest to a country: Canada lists its cities with tickets with changes, linked to a live search', async ({ page }) => {
  await explore(page)
  await page.getByRole('button', { name: 'Cheapest to a country' }).click()
  const pick = page.getByLabel('Country', { exact: true })
  await expect(pick.locator('option', { hasText: 'Canada' })).toHaveCount(1)
  await pick.selectOption({ label: 'Canada · return from PLN 2,919' })
  const places = page.getByRole('list', { name: 'Canada' }).locator('> li')
  await expect(places).toHaveCount(2)
  await expect(places.first()).toContainText('Toronto')
  const toronto = page.getByRole('list', { name: 'Toronto – one way' }).locator('> li')
  await expect(toronto).toHaveCount(3)
  await expect(toronto.first()).toContainText('PLN 1,408')
  await expect(toronto.first()).toContainText('2 changes')
  await expect(toronto.first().getByRole('link', { name: /See on Aviasales/ })).toHaveAttribute('href', /^https:\/\/www\.aviasales\.com\/search\//)
  await expect(places.nth(1)).toContainText('No recent one-way price.')
  // the choice is remembered; back to direct flights
  await page.reload()
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect(page.getByRole('list', { name: 'Canada' }).locator('> li')).toHaveCount(2)
  await page.getByRole('button', { name: 'Direct flights' }).click()
  await expect(page.getByRole('list', { name: 'Destinations' })).toBeVisible()
})

test('explore in a month: only places with a flight then, cheapest price, other airlines not seen that month apart', async ({ page }) => {
  await explore(page)
  await page.getByLabel('When').selectOption('2027-01')
  await expect(page.getByRole('status')).toHaveCount(0, { timeout: 30_000 })
  await expect(page.locator('.summary:visible')).toContainText('in January 2027')
  await expect(page.locator('.summary:visible')).toContainText('more without flights that month')
  const tiles = page.getByRole('list', { name: 'Destinations' }).locator('li')
  await expect(tiles.filter({ hasText: 'Bratislava' })).toContainText('from PLN 67 one way')
  await expect(tiles.filter({ hasText: 'Charleroi' })).toHaveCount(0)      // Ryanair flies there only from March
  await expect(tiles.filter({ hasText: 'Barcelona' })).toHaveCount(1)      // Wizz Air's January timetable

  const unsure = page.locator('details.unsure')
  await expect(unsure).toContainText('not confirmed for January 2027')
  await unsure.locator('summary').click()
  await expect(unsure.getByRole('list', { name: 'Not confirmed' })).toContainText('Amsterdam')

  await page.getByLabel('When').selectOption('')
  await expect(tiles.filter({ hasText: 'Charleroi' })).toHaveCount(1)
})

test('trip: other airlines from return tickets seen on Aviasales, and a helpful empty result', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Weekend & trip/ }).click()
  await page.getByRole('group', { name: 'Suggested weekends' }).getByRole('button', { name: /15 Jan/ }).click()
  await expect(page.getByRole('status')).toHaveCount(0, { timeout: 30_000 })
  const lot = page.getByRole('list', { name: 'Trips' }).locator('li').filter({ hasText: 'LOT' }).first()
  await expect(lot).toContainText('Return ticket seen on Aviasales')
  await expect(lot.getByRole('link', { name: /Check return on Google Flights/ })).toHaveAttribute('href', /google\.com\/travel\/flights/)
  const compare = lot.getByRole('navigation', { name: 'Check the live price' })
  await expect(compare.getByRole('link', { name: /Skyscanner/ })).toHaveAttribute('href', /skyscanner\.net\/transport\/flights\/waw\/.+\/270115\/270117\//)
  await expect(compare.getByRole('link', { name: /Aviasales/ })).toHaveAttribute('href', /aviasales\.com\/search\/WAW1501[A-Z]{3}17011$/)
  await expect(page.getByRole('list', { name: 'Trips' }).locator('li').filter({ hasText: 'Ryanair' }).first()
    .getByRole('navigation', { name: 'Check the live price' })).toHaveCount(0)

  await page.getByLabel('Total max (PLN)').fill('10')
  await expect(page.locator('.note').last()).toContainText('cost more than your total max')
  await page.getByLabel('Total max (PLN)').fill('')
  await page.getByLabel('Time there at least').selectOption('120')
  await expect(page.getByText('No return flights for these days.')).toBeVisible()
})

test('fly to a match: a club, one of its fixtures, airports near the stadium, bus and flights from Poland', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  const fixtures = page.getByRole('region', { name: 'Fixtures' })
  await fixtures.getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await expect(page.getByLabel('Match day')).toHaveValue('2027-01-10')
  await expect(page.getByLabel('Kickoff')).toHaveValue('20:45')
  await expect(page.getByLabel('Fly out of', { exact: true })).toHaveValue('PL')

  const near = page.getByRole('region', { name: 'Airports near the stadium' })
  const bgy = near.locator('li').filter({ hasText: '(BGY)' })
  await expect(bgy).toContainText('50 km · land by Sun 10 Jan 18:55')
  await expect(bgy).toContainText('FlixBus 480')
  await expect(bgy.getByRole('link', { name: /How to get there/ })).toHaveAttribute('href', /google\.com\/maps\/dir\/.*travelmode=transit/)

  const there = page.getByRole('region', { name: /Getting there/ })
  await expect(there).toContainText('Warsaw (WMI) → Bergamo (BGY)')
  await expect(there).not.toContainText('Mon 11 Jan')
  await expect(page.getByRole('region', { name: /Getting back/ })).toContainText('Mon 11 Jan 15:05')
  await expect(page.getByRole('region', { name: 'Best option' })).toContainText('From Warsaw')

  // what was found is said on top, with a jump to the flights – the list of airports comes after them
  const found = page.locator('.found')
  await expect(found).toContainText(/Cheapest: Warsaw, PLN \d+ there and back/)
  await expect(page.getByRole('heading', { level: 2, name: 'Inter Milan – Juventus' })).toBeVisible()
  await expect(found.getByRole('button', { name: /Flights back \(\d+\)/ })).toBeVisible()
  await found.getByRole('button', { name: /Flights there \(\d+\)/ }).click()
  await expect(there).toBeInViewport()
  const order = await page.locator('section[aria-label]').evaluateAll(l => l.map(e => e.getAttribute('aria-label')))
  expect(order.indexOf('Airports near the stadium')).toBeGreaterThan(order.findIndex(x => x?.startsWith('Getting there')))
})

test('fly to a match: picking a match goes down to the flights; the flights there can be narrowed to some landing airports', async ({ page }) => {
  await page.setViewportSize({ width: 412, height: 860 })
  // the saved answers land only at Bergamo: one more flight, to Malpensa, is added to the server's answer
  await page.route(/\/api\/match\/flights\?/, async route => {
    const r = await route.fetch(); const j = await r.json()
    const mxp = j.near.map((n: any) => n.airport).find((a: any) => a.iata === 'MXP')
    if (mxp && j.there.length > 0) {
      const extra = structuredClone(j.there[0])
      extra.near = mxp; extra.legs.at(-1).to = mxp; extra.legs[0].departure = extra.legs[0].departure.replace(/T\d\d:\d\d/, 'T06:01')
      j.there.push(extra)
    }
    await route.fulfill({ response: r, json: j })
  })
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await expect(page.locator('.match-title')).toBeInViewport()

  const filter = page.getByRole('group', { name: 'Landing at' })
  const there = page.getByRole('region', { name: /Getting there/ })
  await expect(filter.getByRole('button', { name: 'All airports' })).toHaveAttribute('aria-pressed', 'true')
  await expect(filter.getByRole('button')).toHaveText(['All airports', 'Milan (MXP)', 'Bergamo (BGY)'])   // nearest the stadium first
  await expect(there).toContainText('→ Milan (MXP)')

  await filter.getByRole('button', { name: 'Bergamo (BGY)' }).click()
  await expect(filter.getByRole('button', { name: 'All airports' })).toHaveAttribute('aria-pressed', 'false')
  await expect(there).not.toContainText('→ Milan (MXP)')
  await expect(there).toContainText('→ Bergamo (BGY)')
  await expect(page.getByRole('region', { name: 'Best option' })).toBeVisible()   // the best option stays on top

  await filter.getByRole('button', { name: 'Milan (MXP)' }).click()                     // several airports at once
  await expect(there).toContainText('→ Milan (MXP)')
  await expect(there).toContainText('→ Bergamo (BGY)')
  await filter.getByRole('button', { name: 'All airports' }).click()
  await expect(filter.getByRole('button', { name: 'Bergamo (BGY)' })).toHaveAttribute('aria-pressed', 'false')
})

test('fly to a match: the results can be narrowed to the city you leave from, remembered for the next match', async ({ page }) => {
  await page.setViewportSize({ width: 412, height: 860 })
  // the saved answers leave only from Warsaw: a dearer flight from Krakow is added
  await page.route(/\/api\/match\/flights\?/, async route => {
    const r = await route.fetch(); const j = await r.json()
    if (j.there.length > 0) {
      const extra = structuredClone(j.there[0])
      extra.legs[0].from = { ...extra.legs[0].from, iata: 'KRK', name: 'Krakow', city: 'Krakow', cityKey: 'KRK' }; extra.pln = 999
      j.cities = [...(j.cities ?? []), { key: 'KRK', city: 'Krakow', pln: 1234 }]
      j.there.push(extra); j.straights.push({ out: extra, back: null, backStraight: false, totalPln: 999, stay: null })
    }
    await route.fulfill({ response: r, json: j })
  })
  const search = async () => {
    await page.goto('/')
    await page.getByRole('tab', { name: /Fly to a match/ }).click()
    await page.getByLabel('Team country').selectOption({ label: 'Italy' })
    await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
    await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  }
  await search()
  const from = page.getByRole('group', { name: 'Leaving from' })
  const there = page.getByRole('region', { name: /Getting there/ })
  const straight = page.getByRole('region', { name: 'Best option' })
  await expect(from.getByRole('button')).toHaveText([/All cities/, /^Warsaw from/, /^Krakow from .*1,234/])   // the cheapest city first
  await expect(straight).toContainText('From Warsaw')
  await from.getByRole('button', { name: /Krakow/ }).click()
  await expect(straight).toContainText('From Krakow')
  await expect(there).not.toContainText('Warsaw')
  await expect(page.locator('.found')).toContainText('Cheapest: Krakow, PLN 1,234')
  await expect(page.locator('.found').getByRole('button', { name: /Flights there \(1\)/ })).toBeVisible()
  if (process.env.SHOT) { await from.scrollIntoViewIfNeeded(); await page.screenshot({ path: `${process.env.SHOT}/leave.png` }) }
  await search()   // the same choice at the next match
  await expect(from.getByRole('button', { name: /Krakow/ })).toHaveAttribute('aria-pressed', 'true')
  await from.getByRole('button', { name: 'All cities' }).click()
  await expect(there).toContainText('Warsaw')
})

test('fly to a match: with many cities a phone shows the three cheapest and the rest after a tap', async ({ page }) => {
  await page.route(/\/api\/match\/flights\?/, async route => {
    const r = await route.fetch(); const j = await r.json()
    if (j.there.length > 0)
      [['KRK', 'Krakow'], ['GDN', 'Gdansk'], ['WRO', 'Wroclaw'], ['POZ', 'Poznan'], ['KTW', 'Katowice'], ['RZE', 'Rzeszow'], ['LUZ', 'Lublin']].forEach(([iata, city], i) => {
        const x = structuredClone(j.there[0])
        x.legs[0].from = { ...x.legs[0].from, iata, name: city, city, cityKey: iata }; x.pln = 900 + i
        j.cities = [...(j.cities ?? []), { key: iata, city, pln: 900 + i }]
        j.there.push(x)
      })
    await route.fulfill({ response: r, json: j })
  })
  await page.setViewportSize({ width: 390, height: 860 })
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  const from = page.getByRole('group', { name: 'Leaving from' })
  await expect(from.getByRole('button', { name: /5 more/ })).toBeVisible()
  await expect(from.getByRole('button', { name: /Lublin/ })).toBeHidden()
  if (process.env.SHOT) { await page.waitForTimeout(1200); await page.screenshot({ path: `${process.env.SHOT}/many.png` }) }
  await from.getByRole('button', { name: /5 more/ }).click()
  await from.getByRole('button', { name: /Lublin/ }).click()
  await from.getByRole('button', { name: /Fewer/ }).click()
  await expect(from.getByRole('button', { name: /Lublin/ })).toBeVisible()      // the chosen one stays in sight
  await expect(from.getByRole('button', { name: /Rzeszow/ })).toBeHidden()
  await page.setViewportSize({ width: 1200, height: 860 })
  await expect(from.getByRole('button', { name: /Rzeszow/ })).toBeVisible()
})

test('fly to a match: a trip card says where to sleep and opens Booking.com for the travellers', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await page.getByLabel('Hotel for').selectOption('2')
  const hotel = page.getByRole('group', { name: 'Hotel' }).first()
  await expect(hotel).toContainText(/night.? in /)
  await expect(hotel).toContainText('2 travellers')
  await expect(hotel.getByRole('link', { name: /Booking\.com/ })).toHaveAttribute('href', /booking\.com\/searchresults\.html\?ss=.*group_adults=2/)
  await expect(hotel.getByRole('link', { name: /on the map/ })).toHaveAttribute('href', /google\.com\/maps\/search\/hotels/)
})

test('fly to a match: one way hides the way back; sort by distance', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await options(page)
  await expect(page.getByRole('region', { name: /Getting back/ })).toBeVisible()
  await page.getByLabel('Trip', { exact: true }).selectOption('oneway')
  await expect(page.getByLabel('Fly back to', { exact: true })).toHaveCount(0)
  await expect(page.getByText(/flying from .*, one way/)).toBeVisible()
  await expect(page.getByRole('region', { name: /Getting there/ })).toContainText('Warsaw (WMI) → Bergamo (BGY)')
  await expect(page.getByRole('region', { name: /Getting back/ })).toHaveCount(0)
  await expect(page.getByRole('region', { name: 'Cheapest trips' })).toHaveCount(0)
  await page.getByLabel('Sort by').selectOption('distance')
  await expect(page.getByLabel('Sort by')).toHaveValue('distance')
  await page.getByLabel('Trip', { exact: true }).selectOption('return')
})

test('fly to a match: out of one city ± km, back to a typed city', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await options(page)
  await page.getByLabel('Fly out of', { exact: true }).selectOption('city')
  await expect(page.getByRole('combobox', { name: 'Fly out of: city or airport' })).toHaveValue(/Warsaw/)
  await page.getByLabel('Fly out of: around it').selectOption('200')
  await page.getByLabel('Fly back to', { exact: true }).selectOption('city')
  const backTo = page.getByRole('combobox', { name: 'Fly back to: city or airport' })
  await backTo.fill('Krak')
  await page.getByRole('option', { name: /Krakow \(KRK\)/ }).click()
  await expect(page.getByText(/flying from Warsaw ± 200 km, back to Krakow/)).toBeVisible()
  await expect(page.getByRole('region', { name: /Getting there/ })).toContainText('Warsaw (WMI) → Bergamo (BGY)')
})

test('fly to a match: the club list is fetched again when the server did not answer the first time', async ({ page }) => {
  let failed = 0
  await page.route('**/api/match/teams', r => (failed++ < 2 ? r.abort() : r.continue()))
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await expect(page.getByLabel('Team country')).toHaveValue('IT')
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
})

test('back from route prices to Explore keeps the filters and the list', async ({ page }) => {
  await explore(page)
  await page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Europe/ }).click()
  const tiles = page.getByRole('list', { name: 'Destinations' }).locator('li')
  await tiles.filter({ hasText: 'Barcelona' }).getByRole('button', { name: 'Barcelona – prices' }).click()
  await expect(page.getByRole('tab', { name: /Route prices/ })).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('button', { name: 'Back to Explore' }).click()
  await expect(page.getByRole('tab', { name: /Explore/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Europe/ })).toHaveAttribute('aria-pressed', 'true')
  await expect(tiles.filter({ hasText: 'Barcelona' })).toBeVisible()
  // picking Route prices from the menu has no back button
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await expect(page.getByRole('button', { name: /Back to/ })).toHaveCount(0)
})

test('explore map: still zoomed to the destinations after being hidden behind another tab', async ({ page }) => {
  const zooms: number[] = []
  page.on('request', r => { const m = r.url().match(/tile\.openstreetmap\.org\/(\d+)\//); if (m) zooms.push(Number(m[1])) })
  await page.addInitScript(() => { localStorage.setItem('explore-view', 'map'); localStorage.setItem('explore-mode', 'direct') })
  await page.route('**/api/routes/**', async r => { await new Promise(f => setTimeout(f, 1000)); await r.continue() })   // a slow answer
  await page.goto('/')
  await page.getByRole('tab', { name: /Flights on a day/ }).click()          // results arrive while the map is hidden
  await page.waitForTimeout(2500)
  zooms.length = 0
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect.poll(() => zooms.length).toBeGreaterThan(0)
  expect(Math.min(...zooms)).toBeGreaterThanOrEqual(3)
})

test('share: a match search becomes a link that opens the same search for a friend', async ({ page, context, browser }) => {
  await context.grantPermissions(['clipboard-read', 'clipboard-write'])
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await options(page)
  await page.getByLabel('Trip', { exact: true }).selectOption('oneway')
  await page.getByRole('button', { name: 'Share this search' }).click()
  await expect(page.getByText('Link copied')).toBeVisible()
  const url = await page.evaluate(() => navigator.clipboard.readText())
  expect(url).toMatch(/\/#\/match\?from=WAW&.*date=2027-01-10&kick=20%3A45&out=PL&oneway=1/)

  // a friend: a new browser without any saved settings
  const friend = await browser.newContext({ locale: 'en-GB', timezoneId: 'Europe/Warsaw' })
  const p = await friend.newPage()
  await p.goto(url)
  await expect(p.getByRole('tab', { name: /Fly to a match/ })).toHaveAttribute('aria-selected', 'true')
  await expect(p.getByLabel('Team', { exact: true })).toHaveValue(/.+/)
  await expect(p.getByLabel('Match day')).toHaveValue('2027-01-10')
  await expect(p.getByLabel('Kickoff')).toHaveValue('20:45')
  await expect(p.getByLabel('Trip', { exact: true })).toHaveValue('oneway')
  await expect(p.getByRole('region', { name: 'Fixtures' }).getByRole('button', { pressed: true })).toContainText('Inter Milan – Juventus')
  await expect(p.getByRole('region', { name: /Getting there/ })).toContainText('Warsaw (WMI) → Bergamo (BGY)')
  await expect(p.getByRole('region', { name: /Getting back/ })).toHaveCount(0)
  // the address follows the search, so a reload opens it again
  await options(p)
  await p.getByLabel('Trip', { exact: true }).selectOption('return')
  await expect(p).toHaveURL(/#\/match\?.*date=2027-01-10/)
  await expect(p).not.toHaveURL(/oneway/)
  await p.reload()
  await expect(p.getByRole('heading', { level: 2, name: 'Inter Milan – Juventus' })).toBeVisible()
  // another search typed into the address of the open page
  await p.evaluate(() => { location.hash = '#/day?from=WAW&date=2027-01-16&max=100' })
  await expect(p.getByLabel('Departure date')).toHaveValue('2027-01-16')
  await friend.close()
})

test('share: links to one day, a trip and route prices open those searches; a broken link opens the matches', async ({ page }) => {
  await page.goto('/#/day?from=WAW&date=2027-01-16&max=100')
  await expect(page.getByRole('tab', { name: /Flights on a day/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByLabel('Departure date')).toHaveValue('2027-01-16')
  await expect(page.getByLabel('Max price (PLN)')).toHaveValue('100')
  const fares = page.getByRole('list', { name: 'Flights' }).locator('li')
  await expect(fares.first()).toContainText('Bratislava')
  await expect(fares.filter({ hasText: 'Barcelona' })).toHaveCount(0)

  await page.goto('about:blank')
  await page.goto('/#/trip?from=WAW&of=2027-01-16&ot=2027-01-16&bf=2027-01-17&bt=2027-01-18&h=6')
  await expect(page.getByLabel('Outbound from')).toHaveValue('2027-01-16')
  await expect(page.getByLabel('Time there at least')).toHaveValue('6')
  await expect(page.locator('.summary:visible')).toContainText('out Sat 16 Jan')

  await page.goto('about:blank')
  await page.goto('/#/route?from=WAW&to=BCN&month=2027-01')
  await expect(page.getByLabel('Month', { exact: true })).toHaveValue('2027-01')
  await expect(page.getByRole('grid', { name: /Warsaw.*→ Barcelona/ }).getByRole('gridcell')).toHaveCount(31)

  await page.goto('about:blank')
  await page.goto('/#/route?from=WAW&to=QQQ')
  await expect(page.getByRole('tab', { name: /Fly to a match/ })).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect(page.getByRole('combobox', { name: 'Flying from' })).toHaveValue(/Warsaw/)
})

test('route prices: a flight there and a flight back picked in two calendars with their own months make one trip', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await page.getByRole('combobox', { name: 'To' }).fill('barcel')
  await page.getByRole('option', { name: /Barcelona/ }).first().click()
  await page.getByLabel('Month', { exact: true }).selectOption('2027-01')

  const out = page.getByRole('grid', { name: /Warsaw.*→ Barcelona/ })
  const back = page.getByRole('grid', { name: /Barcelona.*→ Warsaw/ })
  await out.getByRole('gridcell', { name: /16 January/ }).click()
  await page.getByRole('button', { name: 'Pick as flight there' }).first().click()
  const trip = page.getByRole('region', { name: 'Your trip' })
  await expect(trip).toContainText('Pick a flight back in the second calendar.')
  await expect(out.getByRole('gridcell', { name: /16 January.*picked/ })).toBeVisible()
  // days before the flight there are greyed out in the return calendar
  await expect(back.getByRole('gridcell', { name: /15 January/ })).toBeDisabled()

  // the return calendar steps to February on its own – the outbound stays in January, the pick is kept
  const backCard = page.locator('section.card').filter({ has: back })
  await backCard.getByRole('button', { name: /Next month: February 2027/ }).click()
  await expect(out.getByRole('gridcell')).toHaveCount(31)
  await expect(back.getByRole('gridcell')).toHaveCount(28)
  await backCard.getByRole('button', { name: /Previous month: January 2027/ }).click()
  await expect(trip).toContainText('16 January')

  await back.getByRole('gridcell', { name: /18 January/ }).click()
  await page.getByRole('button', { name: 'Pick as flight back' }).first().click()
  await expect(trip).toContainText(/Your trip · PLN \d+/)
  await expect(trip.getByRole('link', { name: /Book return on|there:/ }).first()).toBeVisible()
  await trip.getByRole('button', { name: 'remove' }).last().click()
  await expect(trip).toContainText('Pick a flight back in the second calendar.')
})

test('route prices: one way hides the return calendar and books just the flight there', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await page.getByRole('combobox', { name: 'To' }).fill('barcel')
  await page.getByRole('option', { name: /Barcelona/ }).first().click()
  await page.getByLabel('Month', { exact: true }).selectOption('2027-01')
  await page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'One way' }).click()
  await expect(page.getByRole('grid', { name: /Barcelona.*→ Warsaw/ })).toHaveCount(0)

  await page.getByRole('grid', { name: /Warsaw.*→ Barcelona/ }).getByRole('gridcell', { name: /16 January/ }).click()
  await page.getByRole('button', { name: 'Pick this flight' }).first().click()
  const box = page.getByRole('region', { name: 'Your trip' })
  await expect(box).toContainText('Your flight')
  await expect(box.getByRole('link', { name: /Book one way on wizzair\.com/ })).toHaveAttribute('href', /\/WAW\/BCN\/2027-01-16\/null\//)
  await page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'There and back' }).click()
  await expect(page.getByRole('grid', { name: /Barcelona.*→ Warsaw/ })).toBeVisible()
  await page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'One way' }).click()

  await page.reload()   // the choice is remembered
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await expect(page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'One way' })).toHaveAttribute('aria-pressed', 'true')
  await page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'There and back' }).click()
  await expect(page.getByRole('group', { name: 'Trip' }).getByRole('button', { name: 'There and back' })).toHaveAttribute('aria-pressed', 'true')
})

test('the page: scripts are kept by the browser for a year, the page itself is checked every time, the map loads only when shown', async ({ page, request }) => {
  const scripts: string[] = []
  page.on('request', r => { if (r.url().includes('/assets/') && r.url().endsWith('.js')) scripts.push(r.url()) })
  await page.goto('/')
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.getByLabel('Departure date').fill('2027-01-16')
  await expect(page.getByRole('list', { name: 'Flights' })).toBeVisible()
  expect(scripts.some(u => u.includes('MapView'))).toBe(false)
  await page.getByRole('group', { name: 'View' }).getByRole('button', { name: /Map/ }).click()
  await expect(page.locator('.leaflet-container')).toBeVisible()
  expect(scripts.some(u => u.includes('MapView'))).toBe(true)

  const main = scripts.find(u => u.includes('/index-'))!
  expect((await request.get(main)).headers()['cache-control']).toContain('immutable')
  expect((await request.get('/')).headers()['cache-control']).toBe('no-cache')
})

test('visit counter: opening the page and a tab is counted; the numbers need the key; the owner stops being counted', async ({ page }) => {
  const visits: string[] = []
  page.on('request', r => { if (r.url().endsWith('/api/visit')) visits.push(r.postData() ?? '') })
  await page.goto('/')
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect.poll(() => visits.length).toBe(2)
  expect(JSON.parse(visits[0])).toMatchObject({ tab: 'match', page: true, firstToday: true, device: 'desktop', lang: 'en' })
  expect(JSON.parse(visits[1])).toEqual({ tab: 'routes' })

  await page.goto('/#/stats')
  await page.getByLabel('Key').fill('wrong')
  await page.getByRole('button', { name: 'Show' }).click()
  await expect(page.getByText('Wrong key.')).toBeVisible()
  await page.getByLabel('Key').fill('e2e-stats-key')
  await page.getByRole('button', { name: 'Show' }).click()
  await expect(page.locator('.stats-total')).toContainText(/\d+ people · \d+ page openings/)
  await expect(page.getByRole('region').filter({ hasText: 'Tabs looked at' }).or(page.locator('section', { hasText: 'Tabs looked at' }))).toContainText('Fly to a match')

  visits.length = 0
  await page.goto('/')                                   // the owner's browser is not counted any more
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.waitForTimeout(500)
  expect(visits).toEqual([])
})

test('watched prices: a star on a flight, the Watched tab with today\'s price, kept after reload, removed again', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.getByLabel('Departure date').fill('2027-01-16')
  const bcn = page.getByRole('list', { name: 'Flights' }).locator('li').filter({ hasText: 'Wizz Air' }).filter({ hasText: 'Barcelona' })
  await bcn.getByRole('button', { name: 'Watch price' }).click()
  await expect(bcn.getByRole('button', { name: 'Watching' })).toHaveAttribute('aria-pressed', 'true')
  await expect(page.getByRole('tab', { name: /Watched/ })).toContainText('1')

  await page.reload()   // kept in the browser
  await page.getByRole('tab', { name: /Watched/ }).click()
  const card = page.getByRole('list', { name: 'Watched flights' }).locator('li')
  await expect(card).toHaveCount(1)
  await expect(card).toContainText('Warsaw → Barcelona')
  await expect(card).toContainText('PLN 469')
  await expect(page.locator('.summary:visible')).toContainText('prices checked')   // checked by itself when the page opened
  await expect(card).toContainText('Same as when added')
  await expect(card).not.toContainText("cheapest price that day")   // Wizz Air's day price covers its departures that day
  await expect(card.getByRole('link', { name: /wizzair\.com/ })).toHaveAttribute('href', /WAW\/BCN\/2027-01-16/)
  await page.getByRole('button', { name: 'Check prices now' }).click()
  await expect(page.getByRole('button', { name: 'Check prices now' })).toBeEnabled()

  await card.getByRole('button', { name: 'Stop watching' }).click()
  await expect(page.getByText('No watched flights yet')).toBeVisible()
})

test('watched prices: a whole match trip (out and back) is one watch with a total', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  const straight = page.getByRole('region', { name: 'Best option' })
  await expect(straight).toContainText('Bergamo (BGY) → Warsaw (WMI)')   // the way back arrives in the background
  await straight.getByRole('button', { name: 'Watch price' }).click()
  await page.getByRole('tab', { name: /Watched/ }).click()
  const card = page.getByRole('list', { name: 'Watched flights' }).locator('li')
  await expect(card).toHaveCount(1)
  await expect(card).toContainText('Total now')
  await expect(card.locator('.pass-leg')).toHaveCount(2)
  await expect(card).toContainText('Inter Milan – Juventus, Sun 10 Jan')
})

test('polish: a Polish browser gets the Polish page, the switch goes back to English and is remembered', async ({ browser }) => {
  const ctx = await browser.newContext({ locale: 'pl-PL', timezoneId: 'Europe/Warsaw' })
  const page = await ctx.newPage()
  await page.route(/tile\.openstreetmap\.org|flagcdn\.com/, r => r.abort())
  await page.addInitScript(() => {
    if (!localStorage.getItem('origin2')) localStorage.setItem('origin2', JSON.stringify({ code: 'WAW', only: false }))
  })
  await explore(page)
  await expect(page.getByText('Tryb pokazowy')).toBeVisible()
  await expect(page.getByRole('combobox', { name: 'Wylot z' })).toHaveValue(/Warszawa – wszystkie lotniska/)
  await expect(page.getByRole('tab', { name: /Odkrywaj/ })).toBeVisible()
  await expect(page.locator('.summary:visible')).toContainText('kierunków bezpośrednich z WAW + WMI')
  await expect(page.getByRole('list', { name: 'Kierunki' }).locator('li').filter({ hasText: 'Mediolan' }).first()).toBeVisible()

  // prices in złoty, dates in Polish
  await page.getByRole('tab', { name: /Loty w wybrany dzień/ }).click()
  await page.getByLabel('Data wylotu').fill('2027-01-16')
  await expect(page.locator('.summary:visible')).toContainText('sobota, 16 stycznia')
  await expect(page.getByRole('list', { name: 'Loty' }).getByText(/^\d+ zł$/).first()).toBeVisible()

  await page.getByRole('group', { name: 'Język' }).getByRole('button', { name: 'EN' }).click()
  await expect(page.getByRole('tab', { name: /Explore/ })).toBeVisible()
  await page.reload()
  await expect(page.getByRole('tab', { name: /Flights on a day/ })).toBeVisible()
  await ctx.close()
})

test('header: the name in both languages leads to a fresh home page, the tabs fit without scrolling', async ({ page }) => {
  await page.goto('/')
  await expect(page).toHaveTitle(/^Fly to Match/)
  // it opens on the matches, which have the only "Flying from"; the other tabs have the one in the header
  await expect(page.getByRole('tab', { name: /Fly to a match/ })).toHaveAttribute('aria-selected', 'true')
  await expect(page.locator('.hero .origin')).toHaveCount(0)
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect(page.locator('.hero .origin')).toBeVisible()
  await direct(page)
  await page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Europe/ }).click()
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.getByRole('link', { name: 'Fly to Match – home page' }).click()
  await expect(page.getByRole('tab', { name: /Fly to a match/ })).toHaveAttribute('aria-selected', 'true')
  await page.getByRole('tab', { name: /Explore/ }).click()
  await expect(page.getByRole('group', { name: 'Continents' }).getByRole('button', { name: /Europe/ })).toHaveAttribute('aria-pressed', 'false')

  // from the Polish address: Polish, and the switch still works
  await page.goto('/?lang=pl')
  await expect(page.getByRole('heading', { name: 'Doleć na mecz', level: 1 })).toBeVisible()
  await expect(page).toHaveTitle(/^Doleć na mecz/)
  const tabs = page.getByRole('tablist', { name: 'Czego szukasz' })
  const hiddenPart = () => tabs.evaluate(e => e.scrollWidth - e.clientWidth)
  expect(await hiddenPart()).toBeLessThanOrEqual(1)
  await page.addStyleTag({ content: '.modes { letter-spacing: 0.06em }' })   // a wider font (Linux, Mac)
  expect(await hiddenPart()).toBeLessThanOrEqual(1)
  if (process.env.SHOT) await page.screenshot({ path: `${process.env.SHOT}/header-pl.png` })
  await page.getByRole('button', { name: 'EN', exact: true }).click()
  await expect(page.getByRole('heading', { name: 'Fly to Match', level: 1 })).toBeVisible()
  if (process.env.SHOT) await page.screenshot({ path: `${process.env.SHOT}/header-en.png` })
})

test('a club page for search engines leads to the search with the match filled in, in its language', async ({ page }) => {
  await page.goto('/pl/mecze')
  await page.getByRole('link', { name: /^Inter Mediolan/ }).click()
  await expect(page.getByRole('heading', { name: 'Jak dolecieć na mecz Interu Mediolan', level: 1 })).toBeVisible()
  await expect(page).toHaveURL(/\/pl\/mecz\/inter-mediolan$/)
  await page.getByRole('link', { name: /Sprawdź loty i ceny/ }).click()
  await expect(page.getByRole('tab', { name: /mecz/i })).toHaveAttribute('aria-selected', 'true')
  await expect(page.getByRole('heading', { name: 'Doleć na mecz', level: 1 })).toBeVisible()
  await expect(page.locator('main')).toContainText('Giuseppe Meazza')
  await page.goto('/en/match/inter-milan')
  await page.getByRole('link', { name: /Check flights and prices/ }).click()
  await expect(page.getByRole('heading', { name: 'Fly to Match', level: 1 })).toBeVisible()   // English, also after the Polish page
  await expect(page.locator('main')).toContainText('Giuseppe Meazza')
})

test('fly to a match: a link to a match opens on its flights, with the other fixtures folded away', async ({ page }) => {
  await page.setViewportSize({ width: 412, height: 860 })
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  const fixtures = page.getByRole('region', { name: 'Fixtures' })
  await fixtures.getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await expect(page.getByRole('heading', { level: 2, name: 'Inter Milan – Juventus' })).toBeInViewport()
  await expect(page).toHaveURL(/date=2027-01-10/)
  const link = page.url()   // the address follows the search

  const friend = await page.context().browser()!.newPage({ viewport: { width: 412, height: 860 } })
  await friend.goto(link)
  const title = friend.locator('.match-title')
  await expect(title).toHaveText('Inter Milan – Juventus')
  await expect(title).toBeInViewport()
  const list = friend.getByRole('region', { name: 'Fixtures' })
  await expect(list.locator('.fixture')).toHaveCount(1)
  await list.getByRole('button', { name: /Other matches \(\d+\)/ }).click()
  expect(await list.locator('.fixture').count()).toBeGreaterThan(1)
  await friend.close()
})

test('support: the coffee link in both languages, on the site and on the club pages', async ({ page }) => {
  await page.setViewportSize({ width: 390, height: 844 })
  for (const [home, list, name] of [['/', '/en/matches', 'Buy me a coffee'], ['/pl/', '/pl/mecze', 'Postaw mi kawę']]) {
    for (const path of [home, list]) {
      await page.goto(path)
      const coffee = page.getByRole('link', { name })
      if (path === home) {   // asked for only under results
        await expect(page.getByRole('region', { name: /Hot matches|Gorące mecze/ })).toBeVisible()
        await expect(coffee).toHaveCount(0)
        await page.locator('.hot-match').first().click()
      }
      await expect(coffee).toHaveAttribute('href', 'https://buycoffee.to/flytomatch')
      await coffee.scrollIntoViewIfNeeded()
      if (process.env.SHOT) await page.screenshot({ path: `${process.env.SHOT}/coffee${path.replaceAll('/', '-')}.png` })
    }
  }
  expect(await page.evaluate(() => document.documentElement.scrollWidth <= innerWidth)).toBe(true)
})

test('fly to a match: only the way back, 2 to 5 days after, kept in a shared link', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await options(page)
  await page.getByLabel('Trip', { exact: true }).selectOption('back')
  await page.getByLabel('Coming back').selectOption('2')
  await expect(page.getByLabel('Leaving home')).toHaveCount(0)
  await expect(page.getByText(/flying back to/)).toBeVisible()
  await expect(page.getByRole('region', { name: /Getting back/ })).toContainText('→ Warsaw (WMI)')
  await expect(page.getByRole('region', { name: /Getting there/ })).toHaveCount(0)
  await expect(page.locator('.found')).toContainText(/for the way back.*Flights back/)
  if (process.env.SHOT) await page.screenshot({ path: `${process.env.SHOT}/only-back.png`, fullPage: true })
  const asked = page.waitForRequest(r => r.url().includes('/api/match/flights') && r.url().includes('after=5&afterFrom=2') && r.url().includes('backOnly=true'))
  await page.getByLabel('Coming back').selectOption('2-5')
  await asked
  await page.goto('about:blank')
  await page.goto('/')   // kept for the next visit
  await page.getByRole('tab', { name: /Fly to a match/ }).click()
  await options(page)
  await expect(page.getByLabel('Coming back')).toHaveValue('2-5')
  await expect(page.getByLabel('Trip', { exact: true })).toHaveValue('back')
  await page.getByLabel('Trip', { exact: true }).selectOption('return')
  await page.getByLabel('Coming back').selectOption('1')
})

test('fly to a match: two flights leaving one airport at the same minute stay two lines while results refresh; "cheapest" waits for all', async ({ page }) => {
  // the server's answer, with the first flight doubled to another airport and twice "still checking"
  let asked = 0
  await page.route(/\/api\/match\/flights\?/, async route => {
    const res = await route.fetch(), data = await res.json()
    if (!data.there?.length) return route.fulfill({ response: res })
    asked++
    const j = { ...data.there[0], legs: data.there[0].legs.map((l: object) => ({ ...l, flightNumber: null })) }
    const twin = { ...j, near: { ...j.near, iata: 'VRN', city: 'Verona' }, legs: j.legs.map((l: { to: object }) => ({ ...l, to: { ...l.to, iata: 'VRN', city: 'Verona' } })) }
    // each answer brings a cheaper flight, which goes before them
    const cheaper = Array.from({ length: Math.min(asked, 4) * 3 - 3 }, (_, i) => ({ ...j, pln: j.pln - 1 - i, legs: j.legs.map((l: { departure: string }) => ({ ...l, departure: l.departure.replace(/T\d\d/, `T${String(i + 1).padStart(2, '0')}`) })) }))
    return route.fulfill({ response: res, json: { ...data, there: [...cheaper, j, twin], pending: Math.max(0, 4 - asked) } })
  })
  await page.goto('/')
  await page.getByLabel('Team country').selectOption({ label: 'Italy' })
  await page.getByLabel('Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await expect(page.locator('.found')).toContainText(/Cheapest.*so far/)
  await expect(page.getByRole('progressbar', { name: 'Timetables checked' })).toBeVisible()
  await expect(page.locator('.found')).not.toContainText('so far', { timeout: 30_000 })
  await expect(page.getByRole('progressbar', { name: 'Timetables checked' })).toHaveCount(0)
  await expect(page.locator('#match-there li')).toHaveCount(8)   // the best eight, the rest on demand
  await page.getByRole('button', { name: 'Show all 11 flights' }).click()
  await expect(page.locator('#match-there li')).toHaveCount(11)   // nine cheaper ones and the two
})

for (const [timezoneId, locale, country, city] of [
  ['Europe/Berlin', 'de-DE', 'Germany', 'Berlin'], ['Europe/Warsaw', 'en-GB', 'Poland', 'Warsaw'],
  ['America/New_York', 'en-US', 'Poland', 'Warsaw'], ['UTC', 'it-IT', 'Italy', 'Rome'],   // nothing known – Poland; no time zone – the language
]) {
  test(`first visit from ${timezoneId} (${locale}): flights from ${country}, and a choice made is kept`, async ({ browser }) => {
    const ctx = await browser.newContext({ timezoneId, locale })   // nothing remembered yet, no location asked
    const page = await ctx.newPage()
    await page.route(/tile\.openstreetmap\.org|flagcdn\.com/, r => r.abort())
    await page.goto('/')
    const from = page.getByLabel('Fly out of', { exact: true })
    await expect(from.locator('option:checked')).toHaveText(country)
    await page.getByRole('tab', { name: /Explore/ }).click()
    await expect(page.getByRole('combobox', { name: 'Flying from' })).toHaveValue(new RegExp(city))
    await page.getByRole('tab', { name: /Fly to a match/ }).click()
    await from.selectOption({ label: 'Spain' })
    await page.reload()
    await expect(from.locator('option:checked')).toHaveText('Spain')
    await ctx.close()
  })
}

test('fly to a match: hot matches before a club is picked, one tap leads to its flights', async ({ page }) => {
  await page.goto('/')
  const hot = page.getByRole('region', { name: 'Hot matches' })
  await expect(hot.getByRole('heading')).toContainText('Big matches as a 2-day trip')
  expect(await hot.getByRole('button').count()).toBeLessThanOrEqual(3)
  await expect(hot.locator('.hot-price').first()).toContainText(/from PLN|no two-day trip/, { timeout: 30_000 })
  await hot.getByRole('button', { name: /Inter Milan – Juventus/ }).click()
  await expect(page.getByRole('region', { name: 'Fixtures' }).getByRole('button', { pressed: true })).toContainText('Juventus')
  await expect(page.locator('.summary')).toContainText('20:45')
  await expect(hot).toHaveCount(0)
  // a two-day trip: there on match day, home the day after
  await expect(page.getByLabel('Leaving home')).toHaveValue('0')
  await expect(page.getByLabel('Coming back')).toHaveValue('1')
  // only for that match: the usual settings stay as they were
  expect(await page.evaluate(() => [localStorage.getItem('match-before'), localStorage.getItem('match-after')])).toEqual([null, null])
})

test('empty screens lead somewhere: watched prices to the matches, route prices to three popular routes', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Route prices/ }).click()
  await page.getByLabel('Month', { exact: true }).selectOption('2027-01')
  const popular = page.getByRole('list', { name: 'Popular routes' }).getByRole('button')
  await expect(popular).toHaveCount(3)
  await expect(popular.first()).toContainText('from PLN')
  await popular.first().click()
  await expect(page.getByRole('grid').first()).toBeVisible()
  await page.getByRole('tab', { name: /Watched/ }).click()
  await page.getByRole('button', { name: 'Find a flight to a match' }).click()
  await expect(page.getByRole('tab', { name: /Fly to a match/ })).toHaveAttribute('aria-selected', 'true')
})

test('switching the language keeps the open tab, also one without a search', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Watched/ }).click()
  await page.getByRole('button', { name: 'PL', exact: true }).click()
  await expect(page.getByRole('tab', { name: /Obserwowane/ })).toHaveAttribute('aria-selected', 'true')
  // only for the switch: a later visit starts on the match again
  await page.reload()
  await expect(page.getByRole('tab', { name: /Doleć na mecz/ })).toHaveAttribute('aria-selected', 'true')
})

test('the country list closes with Escape and the chosen country is in the shared address', async ({ page }) => {
  await page.goto('/')
  await page.getByRole('tab', { name: /Flights on a day/ }).click()
  await page.getByLabel('Departure date').fill('2027-01-09')
  const countries = page.getByRole('button', { name: /^Countries/ })
  await countries.click()
  const list = page.getByRole('dialog', { name: 'Countries' })
  const first = list.getByRole('checkbox').first()
  await first.check()
  await page.keyboard.press('Escape')
  await expect(list).toHaveCount(0)
  await expect(countries).toBeFocused()
  await expect(page).toHaveURL(/cc=[A-Z]{2}/)
  const shown = await page.locator('.toolbar .summary b').innerText()
  await page.reload()
  await expect(page.getByRole('button', { name: 'Countries (1)' })).toBeVisible()
  await expect(page.locator('.toolbar .summary b')).toHaveText(shown)
})

test('another country of the club clears the search for the old one', async ({ page }) => {
  await page.goto('/#/match?from=WAW&mode=team&lat=45.4781&lon=9.1240&vc=IT&vn=San+Siro&date=2027-01-10&kick=20:45&out=PL&back=same&n=1&r=250&b=2&a=1')
  await expect(page.getByRole('heading', { name: /San Siro/ })).toBeVisible()
  await page.getByLabel('Team country').selectOption('ES')
  await expect(page.getByRole('heading', { name: /San Siro/ })).toHaveCount(0)
  await expect(page.getByText('Looking for flights')).toHaveCount(0)
})
