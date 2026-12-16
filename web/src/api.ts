import type { Airport, DayResult, MonthResult, Origin, RoutesResult, TripResult, TripWindow } from './types'

async function get<T>(url: string): Promise<T> {
  const r = await fetch(url)
  if (!r.ok) {
    const body = await r.json().catch(() => null)
    throw new Error(body?.error ?? `Server error (${r.status})`)
  }
  return r.json()
}

const scope = (o: Origin) => (o.only ? '&only=true' : '')
let listed: Promise<Airport[]> | null = null

export const api = {
  health: () => get<{ ok: boolean; today: string; demo: boolean }>('/api/health'),
  search: (q: string) => get<Airport[]>(`/api/airports?q=${encodeURIComponent(q)}`),
  /** The airline airports for the picker – loaded once. */
  listed: () => (listed ??= get<Airport[]>('/api/airports/list').catch(e => { listed = null; throw e })),
  airport: (code: string) => get<{ airport: Airport; cityAirports: Airport[] }>(`/api/airports/${code}`),
  routes: (o: Origin, month = '') => get<RoutesResult>(`/api/routes/${o.airport.iata}?x=1${scope(o)}${month ? `&month=${month}` : ''}`),
  day: (o: Origin, date: string) => get<DayResult>(`/api/day/${o.airport.iata}?date=${date}${scope(o)}`),
  month: (from: string, to: string, month: string) => get<MonthResult>(`/api/month?from=${from}&to=${to}&month=${month}`),
  weekends: () => get<TripWindow[]>('/api/weekends'),
  trip: (o: Origin, w: TripWindow, minHours: number) =>
    get<TripResult>(`/api/trip/${o.airport.iata}?outFrom=${w.outFrom}&outTo=${w.outTo}&backFrom=${w.backFrom}&backTo=${w.backTo}&minHours=${minHours}${scope(o)}`),
}
