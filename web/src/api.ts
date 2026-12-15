import type { Airport, DayResult, MonthResult, RoutesResult, WeekendResult, WeekendWindow } from './types'

async function get<T>(url: string): Promise<T> {
  const r = await fetch(url)
  if (!r.ok) {
    const body = await r.json().catch(() => null)
    throw new Error(body?.error ?? `Server error (${r.status})`)
  }
  return r.json()
}

export const api = {
  health: () => get<{ ok: boolean; today: string; demo: boolean }>('/api/health'),
  search: (q: string) => get<Airport[]>(`/api/airports?q=${encodeURIComponent(q)}`),
  airport: (code: string) => get<{ airport: Airport; cityAirports: Airport[] }>(`/api/airports/${code}`),
  routes: (code: string) => get<RoutesResult>(`/api/routes/${code}`),
  day: (code: string, date: string) => get<DayResult>(`/api/day/${code}?date=${date}`),
  month: (from: string, to: string, month: string) => get<MonthResult>(`/api/month?from=${from}&to=${to}&month=${month}`),
  weekends: () => get<WeekendWindow[]>('/api/weekends'),
  weekend: (code: string, friday: string, minHours: number) => get<WeekendResult>(`/api/weekend/${code}?friday=${friday}&minHours=${minHours}`),
}
