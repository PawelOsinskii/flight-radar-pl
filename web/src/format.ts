import { locale, pl, t } from './i18n'
import type { Airport, Fare, Verdict } from './types'

const plnFmt = new Intl.NumberFormat(locale, { maximumFractionDigits: 0 })
/** Prices are kept in Polish złoty (PLN), converted at the NBP rate. */
export const pln = (v: number | null | undefined) => (v == null ? '–' : pl ? `${plnFmt.format(Math.round(v))} zł` : `PLN ${plnFmt.format(Math.round(v))}`)

const regions = new Intl.DisplayNames([pl ? 'pl' : 'en'], { type: 'region' })
export const country = (code: string) => {
  if (code === 'EH') return t('Western Sahara', 'Sahara Zachodnia')   // some browsers have no name for it
  try { return code ? regions.of(code.toUpperCase()) ?? code : '' } catch { return code }
}

export const flag = (code: string) =>
  code && code.length === 2 ? String.fromCodePoint(...[...code.toUpperCase()].map(c => 0x1f1a5 + c.charCodeAt(0))) : ''

export const place = (a: Airport) => `${a.city || a.name} (${a.iata})`

const dayFmt = new Intl.DateTimeFormat(locale, { weekday: 'short', day: 'numeric', month: 'short' })
const longFmt = new Intl.DateTimeFormat(locale, { weekday: 'long', day: 'numeric', month: 'long' })
const monthFmt = new Intl.DateTimeFormat(locale, { month: 'long', year: 'numeric' })
const local = (iso: string) => new Date(iso.length === 10 ? `${iso}T12:00:00` : iso)
export const day = (iso: string) => dayFmt.format(local(iso))
export const longDay = (iso: string) => longFmt.format(local(iso))
export const monthName = (yyyyMm: string) => monthFmt.format(local(`${yyyyMm}-01`))
/** A match day with its year: a list often runs over the New Year. */
export const dayYear = (iso: string) => `${day(iso)} ${iso.slice(0, 4)}`
/** The landing time; a flight that lands the next day says so. */
export const landing = (f: { departure: string; arrival: string | null }) =>
  !f.arrival ? '' : f.arrival.slice(0, 10) > f.departure.slice(0, 10) ? `${time(f.arrival)} ${t('(next day)', '(następnego dnia)')}` : time(f.arrival)
export const time = (iso: string | null) => (iso ? iso.slice(11, 16) : '')

export const isoDate = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`

/** "Today" according to the server (in demo mode: the fixed date of the saved prices). */
let serverToday: string | null = null
export const setToday = (d: string) => { serverToday = d }
export const today = () => serverToday ? new Date(`${serverToday}T12:00:00`) : new Date()

export function nextSaturday(from = today()) {
  const d = new Date(from)
  d.setDate(d.getDate() + ((6 - d.getDay() + 7) % 7 || 7))
  return isoDate(d)
}

export const verdictLabel: Record<Verdict, string> = {
  Great: t('🔥 great price', '🔥 świetna cena'), Good: t('👍 good price', '👍 dobra cena'), Typical: t('typical price', 'typowa cena'),
  Expensive: t('💸 expensive', '💸 drogo'), Unknown: t('not enough data', 'za mało danych'),
}

export const ago = (utc: string) => {
  const h = Math.round((Date.now() - new Date(utc.endsWith('Z') ? utc : `${utc}Z`).getTime()) / 3_600_000)
  const d = Math.round(h / 24)
  if (pl) return h < 1 ? 'przed chwilą' : h < 24 ? `${h} h temu` : d === 1 ? 'wczoraj' : `${d} dni temu`
  return h < 1 ? 'just now' : h < 24 ? `${h} h ago` : d === 1 ? 'a day ago' : `${d} days ago`
}

/** The colours of a price calendar: every day against the other days of the month shown (the cheapest fifth, half, most, the dearest fifth). */
export function monthVerdict(prices: number[]): (price: number) => Verdict {
  const s = [...prices].sort((a, b) => a - b)
  if (s.length < 4 || s[s.length - 1] <= s[0] * 1.05) return () => 'Typical'
  const at = (q: number) => s[Math.floor((s.length - 1) * q)]
  const [low, mid, high] = [at(0.2), at(0.5), at(0.8)]
  return p => (p <= low ? 'Great' : p <= mid ? 'Good' : p <= high ? 'Typical' : 'Expensive')
}

/** The total of the prices as shown: 66 + 75 is 141, never 142. */
export const sum = (a: number, b: number) => Math.round(a) + Math.round(b)

/** The cheapest there-and-back pair of days, 2 to 4 days apart; null – none. */
export function shortTrip(out: Fare[], back: Fare[]): { out: Fare; back: Fare; pln: number } | null {
  const best = (l: Fare[]) => l.reduce((m, f) => { const d = f.departure.slice(0, 10), x = m.get(d); if (f.pln != null && (!x || f.pln < x.pln!)) m.set(d, f); return m }, new Map<string, Fare>())
  const backs = best(back)
  let top: { out: Fare; back: Fare; pln: number } | null = null
  for (const [d, o] of best(out)) for (const n of [2, 3, 4]) {
    const b = backs.get(addDays(d, n))
    if (b && (!top || sum(o.pln!, b.pln!) < top.pln)) top = { out: o, back: b, pln: sum(o.pln!, b.pln!) }
  }
  return top
}

/** The month a price search opens on: the last week of a month is nearly over, so the next one. */
export const openingMonth = () => { const d = today(); return months()[new Date(d.getFullYear(), d.getMonth() + 1, 0).getDate() - d.getDate() < 7 ? 1 : 0] }

/** How much cheaper than the route's typical price (positive = a deal), or null without enough history. */
export const dealPercent = (price: number | null, median: number | null) =>
  price == null || median == null || median <= 0 ? null : Math.round((1 - price / median) * 100)

export const addDays = (iso: string, n: number) => {
  const d = new Date(`${iso}T12:00:00`)
  d.setDate(d.getDate() + n)
  return isoDate(d)
}

/** The current month and the next 11 as yyyy-mm (airlines sell about a year ahead). */
export function months() {
  const d = today()
  return Array.from({ length: 12 }, (_, i) => isoDate(new Date(d.getFullYear(), d.getMonth() + i, 1)).slice(0, 7))
}
