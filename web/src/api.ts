import { lang } from './i18n'
import { sideQuery } from './Places'
import type { LegNow, WatchLeg } from './watch'
import type { Airport, DayResult, FarResult, Fare, MonthResult, Origin, RoutesResult, TripResult, TripWindow, Fixture, MatchQuery, MatchResult, Team, TransitInfo } from './types'

async function get<T>(url: string): Promise<T> {
  const r = await fetch(url, { headers: { 'X-Lang': lang } })
  if (!r.ok) {
    const body = await r.json().catch(() => null)
    throw new Error(body?.error ?? `Server error (${r.status})`)
  }
  return r.json()
}

const scope = (o: Origin) => (o.only ? '&only=true' : '')
let listed: Promise<Airport[]> | null = null

/** "1" – up to 1 day after the match; "2-5" – from the 2nd to the 5th day after. */
const afterQuery = (a: string) => { const [x, y] = a.split('-'); return y ? `&after=${y}&afterFrom=${x}` : `&after=${x}` }

export const api = {
  health: () => get<{ ok: boolean; today: string; demo: boolean }>('/api/health'),
  search: (q: string) => get<Airport[]>(`/api/airports?q=${encodeURIComponent(q)}`),
  /** The airline airports for the picker – loaded once. */
  listed: () => (listed ??= get<Airport[]>('/api/airports/list').catch(e => { listed = null; throw e })),
  airport: (code: string) => get<{ airport: Airport; cityAirports: Airport[] }>(`/api/airports/${code}`),
  far: (o: Origin, month: string, country: string) =>
    get<FarResult>(`/api/far/${o.airport.iata}?x=1${month ? `&month=${month}` : ''}${country ? `&country=${country}` : ''}`).then(r => ({ ...r, pending: 0 })),
  routes: (o: Origin, month = '') => get<RoutesResult>(`/api/routes/${o.airport.iata}?x=1${scope(o)}${month ? `&month=${month}` : ''}`),
  day: (o: Origin, date: string) => get<DayResult>(`/api/day/${o.airport.iata}?date=${date}${scope(o)}`),
  month: (from: Origin, to: string, month: string) => get<MonthResult>(`/api/month?from=${from.airport.iata}&to=${to}&month=${month}${scope(from)}`),
  returnLink: (o: Fare, b: Fare) => get<{ link: string | null }>(`/api/return-link?outAirline=${o.airline}&outFrom=${o.from.iata}&outTo=${o.to.iata}&outDay=${o.departure.slice(0, 10)}` +
    `&backAirline=${b.airline}&backFrom=${b.from.iata}&backTo=${b.to.iata}&backDay=${b.departure.slice(0, 10)}`),
  weekends: () => get<TripWindow[]>('/api/weekends'),
  trip: (o: Origin, w: TripWindow, minHours: number) =>
    get<TripResult>(`/api/trip/${o.airport.iata}?outFrom=${w.outFrom}&outTo=${w.outTo}&backFrom=${w.backFrom}&backTo=${w.backTo}&minHours=${minHours}${scope(o)}`),
  teams: () => (teams ??= get<Team[]>('/api/match/teams').catch(e => { teams = null; throw e })),
  fixtures: (team: string) => get<{ fixtures: Fixture[]; notes: string[] }>(`/api/match/fixtures?team=${encodeURIComponent(team)}`),
  hot: (from: string) => get<Fixture[]>(`/api/match/hot?from=${from}`),
  match: (q: MatchQuery) => get<MatchResult>(`/api/match/flights?lat=${q.lat}&lon=${q.lon}&country=${q.country}&kickoff=${q.kickoff}` +
    `&radius=${q.radius}&before=${q.before}${afterQuery(q.after)}&changes=${q.changes ? 'yes' : 'auto'}&travellers=${q.travellers}` +
    sideQuery('from', q.out) + (q.oneWay ? '&oneWay=true' : q.backOnly ? '&backOnly=true' : sideQuery('to', q.back))),
  /** Today's prices of watched flights (they are kept in the browser). */
  watch: async (legs: WatchLeg[]): Promise<{ prices: LegNow[]; notes: string[] }> => {
    const r = await fetch('/api/watch', { method: 'POST', headers: { 'Content-Type': 'application/json', 'X-Lang': lang }, body: JSON.stringify({ legs }) })
    if (!r.ok) throw new Error((await r.json().catch(() => null))?.error ?? `Server error (${r.status})`)
    return r.json()
  },
  transit: async (airport: string, q: MatchQuery): Promise<TransitInfo | null> => {
    const r = await fetch(`/api/match/transit?airport=${airport}&lat=${q.lat}&lon=${q.lon}&country=${q.country}&kickoff=${q.kickoff}`, { headers: { 'X-Lang': lang }, signal: AbortSignal.timeout(20_000) })   // then the link to the map instead
    return r.status === 200 ? r.json() : null
  },
}
let teams: Promise<Team[]> | null = null
