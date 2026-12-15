import type { Airport, Verdict } from './types'

const plnFmt = new Intl.NumberFormat('pl-PL', { maximumFractionDigits: 0 })
export const pln = (v: number | null | undefined) => (v == null ? '–' : `${plnFmt.format(Math.round(v))} zł`)

const regions = new Intl.DisplayNames(['pl'], { type: 'region' })
export const country = (code: string) => {
  try { return code ? regions.of(code.toUpperCase()) ?? code : '' } catch { return code }
}

export const flag = (code: string) =>
  code && code.length === 2 ? String.fromCodePoint(...[...code.toUpperCase()].map(c => 0x1f1a5 + c.charCodeAt(0))) : ''

export const place = (a: Airport) => `${a.city || a.name} (${a.iata})`

const dayFmt = new Intl.DateTimeFormat('pl-PL', { weekday: 'short', day: 'numeric', month: 'short' })
const longFmt = new Intl.DateTimeFormat('pl-PL', { weekday: 'long', day: 'numeric', month: 'long' })
const monthFmt = new Intl.DateTimeFormat('pl-PL', { month: 'long', year: 'numeric' })
const local = (iso: string) => new Date(iso.length === 10 ? `${iso}T12:00:00` : iso)
export const day = (iso: string) => dayFmt.format(local(iso))
export const longDay = (iso: string) => longFmt.format(local(iso))
export const monthName = (yyyyMm: string) => monthFmt.format(local(`${yyyyMm}-01`))
export const time = (iso: string | null) => (iso ? iso.slice(11, 16) : '')

export const isoDate = (d: Date) =>
  `${d.getFullYear()}-${String(d.getMonth() + 1).padStart(2, '0')}-${String(d.getDate()).padStart(2, '0')}`

/** „Dziś” według serwera (w trybie pokazowym stała data zapisanych cen). */
let serverToday: string | null = null
export const setToday = (d: string) => { serverToday = d }
export const today = () => serverToday ? new Date(`${serverToday}T12:00:00`) : new Date()

export function nextSaturday(from = today()) {
  const d = new Date(from)
  d.setDate(d.getDate() + ((6 - d.getDay() + 7) % 7 || 7))
  return isoDate(d)
}

export const verdictLabel: Record<Verdict, string> = {
  Great: '🔥 świetna cena', Good: '👍 dobra cena', Typical: 'typowa cena', Expensive: '💸 drogo', Unknown: 'za mało danych',
}

export const ago = (utc: string) => {
  const h = Math.round((Date.now() - new Date(utc.endsWith('Z') ? utc : `${utc}Z`).getTime()) / 3_600_000)
  return h < 1 ? 'przed chwilą' : h < 24 ? `${h} godz. temu` : `${Math.round(h / 24)} dni temu`
}
