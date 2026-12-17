// README screenshots from the demo mode (saved January 2027 answers – no personal data):
//   start the app with --Demo true, then:  node screenshots.mjs http://localhost:5097
import { chromium, devices } from '@playwright/test'

const base = process.argv[2] ?? 'http://localhost:5070'
const out = new URL('../docs/screenshots/', import.meta.url).pathname.replace(/^\/([A-Z]:)/, '$1')
const browser = await chromium.launch({ channel: process.env.CI ? undefined : 'msedge' })

async function open(options = {}, lang = 'en') {
  const ctx = await browser.newContext({ viewport: { width: 1280, height: 860 }, deviceScaleFactor: 1, locale: 'en-GB', ...options })
  const page = await ctx.newPage()
  await page.route(/flagcdn\.com/, r => r.abort())
  await page.addInitScript(l => {
    localStorage.setItem('origin2', JSON.stringify({ code: 'WAW', only: false }))
    localStorage.setItem('lang', l)
  }, lang)
  await page.goto(base)
  // the demo banner is for testers – not for the pictures
  await page.addStyleTag({ content: '.content > .note:first-child { display: none }' })
  return page
}
const settle = page => page.waitForFunction(() => !document.querySelector('.progress, .loading'), null, { timeout: 30000 }).then(() => page.waitForTimeout(700))
const shot = async (page, name, full = false) => { await page.evaluate(() => window.scrollTo(0, 0)); await page.screenshot({ path: out + name, fullPage: full }); console.log(name) }

const tab = (page, name) => page.getByRole('tab', { name: new RegExp(name) }).click()

async function match(page, pl = false) {
  await tab(page, pl ? 'Doleć na mecz' : 'Fly to a match')
  await page.getByLabel(pl ? 'Kraj drużyny' : 'Team country').selectOption({ label: pl ? 'Włochy' : 'Italy' })
  await page.getByLabel(pl ? 'Drużyna' : 'Team', { exact: true }).selectOption({ label: 'Inter Milan' })
  await page.getByRole('region', { name: pl ? 'Terminarz' : 'Fixtures' }).getByRole('button', { name: /Internazionale – Juventus/ }).click()
  await page.getByRole('region', { name: pl ? 'Prosto do miasta' : 'Straight to the city' }).waitFor()
  await settle(page)
}

// warm up: the first search fetches the price calendars in the background, so the ratings are there for the pictures
for (const url of ['/api/day/WAW?date=2027-01-16', '/api/trip/WAW?outFrom=2027-01-15&outTo=2027-01-16&backFrom=2027-01-17&backTo=2027-01-18'])
  for (let i = 0; i < 60; i++) {
    const r = await fetch(base + url)
    if (!r.ok || (await r.json()).pending === 0) break
    await new Promise(res => setTimeout(res, 1000))
  }

let p = await open()
await settle(p)
await shot(p, 'explore.png')
await p.getByRole('group', { name: 'View' }).getByRole('button', { name: /Map/ }).click()
await p.waitForTimeout(2500)
await shot(p, 'routes.png')

p = await open()
await match(p)
const top = await p.getByRole('region', { name: 'Airports near the stadium' }).evaluate(e => e.getBoundingClientRect().top + window.scrollY - 16)
await p.screenshot({ path: out + 'match.png', fullPage: true, clip: { x: 0, y: top, width: 1280, height: 1100 } }); console.log('match.png')

p = await open()
await tab(p, 'One day')
await p.getByLabel('Departure date').fill('2027-01-16')
await p.getByLabel('Departure date').blur()
await settle(p)
await p.locator('select[aria-label="Sort"]:visible').selectOption('deal')
await shot(p, 'day.png')
// watch two flights for the Watched tab
const flights = p.getByRole('list', { name: 'Flights' }).locator('li')
await flights.filter({ hasText: 'Wizz Air' }).filter({ hasText: 'Barcelona' }).getByRole('button', { name: 'Watch price' }).click()
await flights.nth(0).getByRole('button', { name: 'Watch price' }).click()
await tab(p, 'Watched')
await p.getByRole('list', { name: 'Watched flights' }).locator('li').first().waitFor()
await settle(p)
await shot(p, 'watched.png')

p = await open()
await tab(p, 'Trip')
await p.getByRole('group', { name: 'Suggested weekends' }).getByRole('button', { name: /15 Jan/ }).click()
await p.getByLabel('Time there at least').selectOption('6')
await settle(p)
await shot(p, 'trip.png')

p = await open()
await tab(p, 'Route prices')
await p.getByRole('combobox', { name: 'To' }).fill('barcel')
await p.getByRole('option', { name: /Barcelona/ }).first().click()
await p.getByLabel('Month', { exact: true }).selectOption('2027-01')
await settle(p)
await p.getByRole('grid', { name: /Warsaw.*→ Barcelona/ }).getByRole('gridcell', { name: /16 January/ }).click()
await shot(p, 'route.png')

// phones: Polish "Fly to a match", English "One day" in dark mode
p = await open({ ...devices['Pixel 7'] }, 'pl')
await match(p, true)
await p.getByRole('region', { name: 'Prosto do miasta' }).scrollIntoViewIfNeeded()
await p.screenshot({ path: out + 'phone-match-pl.png' }); console.log('phone-match-pl.png')

p = await open({ ...devices['Pixel 7'], colorScheme: 'dark' })
await tab(p, 'One day')
await p.getByLabel('Departure date').fill('2027-01-16')
await p.getByLabel('Departure date').blur()
await settle(p)
await p.locator('select[aria-label="Sort"]:visible').selectOption('deal')
await p.getByRole('list', { name: 'Flights' }).scrollIntoViewIfNeeded()
await p.screenshot({ path: out + 'phone-day.png' }); console.log('phone-day.png')

await browser.close()
