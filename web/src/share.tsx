import { createContext, useContext, useEffect, useState } from 'react'
import { api } from './api'
import { Share as ShareIcon } from './icons'
import { CONTINENTS } from './continents'
import type { Place } from './Filters'
import { parseSide, type Side } from './Places'
import { HOME } from './home'
import type { Airport, Origin, TripWindow } from './types'
import { t } from './i18n'

/**
 * A link to a search, e.g. #/match?from=WAW&team=...&date=2027-01-09 – whoever opens it sees the same search
 * (the prices are looked up again, so they are fresh). Nothing personal is in it: only the search itself.
 */
export type Venue = { lat: number; lon: number; country: string; name: string }
export type MatchShare = {
  mode: 'team' | 'place'; team?: string; teamCc?: string; place?: Airport; venue: Venue; date: string; kick: string
  out: Side; back: Side; oneWay: boolean; backOnly?: boolean; travellers: number; radius: number; before: number; after: string; changes: boolean
}
export type Shared =
  | { tab: 'routes'; month: string; place?: Place }
  | { tab: 'day'; date: string; max: string; place?: Place }
  | { tab: 'trip'; w: TripWindow; minHours: number; max: string; place?: Place }
  | { tab: 'route'; to: Airport; month: string }
  | { tab: 'match'; match: MatchShare }

/** When to come back: up to 0, 1 or 2 days after the match, or in a span of days. */
export const AFTER = ['0', '1', '2', '2-5', '5-7']
const DATE = /^\d{4}-\d{2}-\d{2}$/
const MONTH = /^\d{4}-\d{2}$/
const IATA = /^[A-Z]{3}$/

const sideCode = (s: Side) => s.kind === 'same' ? 'same' : s.kind === 'country' ? s.cc : `${s.airport.iata}.${s.only ? 1 : 0}.${s.km}`

/** The address of a search: the page address + #/tab?parameters. */
export function shareUrl(origin: Origin, s: Shared, base = `${location.origin}${location.pathname}`): string {
  const p = new URLSearchParams({ from: origin.airport.iata })
  if (origin.only) p.set('only', '1')
  const set = (k: string, v: string | number | boolean | undefined) => { if (v !== undefined && v !== '' && v !== false) p.set(k, String(v === true ? 1 : v)) }
  // the picked continents and countries
  const where = (x?: Place) => { set('ct', x?.continents.join('.')); set('cc', x?.countries.join('.')) }
  switch (s.tab) {
    case 'routes': set('month', s.month); where(s.place); break
    case 'day': set('date', s.date); set('max', s.max); where(s.place); break
    case 'trip': set('of', s.w.outFrom); set('ot', s.w.outTo); set('bf', s.w.backFrom); set('bt', s.w.backTo); set('h', s.minHours); set('max', s.max); where(s.place); break
    case 'route': set('to', s.to.iata); set('month', s.month); break
    case 'match': {
      const m = s.match
      set('mode', m.mode); set('team', m.team); set('cc', m.teamCc); set('place', m.place?.iata)
      set('lat', m.venue.lat.toFixed(4)); set('lon', m.venue.lon.toFixed(4)); set('vc', m.venue.country); set('vn', m.venue.name)
      set('date', m.date); set('kick', m.kick); set('out', sideCode(m.out))
      if (m.oneWay) set('oneway', true); else if (m.backOnly) set('backonly', true); else set('back', sideCode(m.back))
      set('n', m.travellers); set('r', m.radius); set('b', m.before); set('a', m.after); set('ch', m.changes)
      break
    }
  }
  return `${base}#/${s.tab}?${p}`
}

/** A link without the departure (from a club's page) starts where this visitor flies from. */
const keptFrom = (): Side => {
  const home: Side = { kind: 'country', cc: HOME.cc }
  try { return parseSide(localStorage.getItem('match-from') ?? '', home) } catch { return home }
}

type Lookup = (code: string) => Promise<Airport>
const lookup: Lookup = code => api.airport(code).then(i => i.airport)

async function side(code: string | null, fallback: Side, find: Lookup): Promise<Side> {
  if (!code) return fallback
  if (code === 'same') return { kind: 'same' }
  if (/^[A-Z]{2}$/.test(code)) return { kind: 'country', cc: code }
  const [iata, only, km] = code.split('.')
  if (!IATA.test(iata)) return fallback
  return { kind: 'city', airport: await find(iata), only: only === '1', km: Math.max(0, Math.min(500, Number(km) || 0)) }
}

/** Reads a shared search from the address (#/tab?...). Anything wrong or missing falls back to the usual settings. */
export async function readShared(hash: string, find: Lookup = lookup): Promise<{ from?: { code: string; only: boolean }; shared: Shared | null }> {
  const m = /^#\/(routes|day|trip|route|match)(?:\?(.*))?$/.exec(hash)
  if (!m) return { shared: null }
  const tab = m[1] as Shared['tab']
  const p = new URLSearchParams(m[2] ?? '')
  const g = (k: string) => p.get(k)
  const from = g('from') && IATA.test(g('from')!) ? { code: g('from')!, only: g('only') === '1' } : undefined
  const num = (k: string, d: number) => { const v = Number(g(k)); return g(k) !== null && Number.isFinite(v) ? v : d }
  const date = (k: string) => (DATE.test(g(k) ?? '') ? g(k)! : '')
  const month = (k: string) => (MONTH.test(g(k) ?? '') ? g(k)! : '')
  const max = /^\d+$/.test(g('max') ?? '') ? g('max')! : ''
  const place: Place = {
    continents: CONTINENTS.map(c => c.id).filter(c => (g('ct') ?? '').split('.').includes(c)),
    countries: (g('cc') ?? '').split('.').filter(c => /^[A-Z]{2}$/.test(c)),
  }
  try {
    switch (tab) {
      case 'routes': return { from, shared: { tab, month: month('month'), place } }
      case 'day': return { from, shared: date('date') ? { tab, date: date('date'), max, place } : null }
      case 'trip': {
        const w = { outFrom: date('of'), outTo: date('ot'), backFrom: date('bf'), backTo: date('bt') }
        return { from, shared: Object.values(w).every(Boolean) ? { tab, w, minHours: num('h', 24), max, place } : null }
      }
      case 'route': {
        const to = g('to')
        return { from, shared: to && IATA.test(to) ? { tab, to: await find(to), month: month('month') } : null }
      }
      case 'match': {
        const lat = num('lat', NaN), lon = num('lon', NaN)
        if (!Number.isFinite(lat) || !Number.isFinite(lon) || !date('date')) return { from, shared: null }
        const kick = /^\d{2}:\d{2}$/.test(g('kick') ?? '') ? g('kick')! : '20:00'
        const place = g('mode') === 'place' && g('place') && IATA.test(g('place')!) ? await find(g('place')!) : undefined
        const match: MatchShare = {
          mode: place ? 'place' : 'team', team: g('team') ?? undefined, teamCc: g('cc') ?? undefined, place,
          venue: { lat, lon, country: g('vc') ?? '', name: g('vn') ?? '' }, date: date('date'), kick,
          out: await side(g('out'), keptFrom(), find), back: await side(g('back'), { kind: 'same' }, find),
          oneWay: g('oneway') === '1', backOnly: g('backonly') === '1', travellers: Math.max(1, Math.min(9, num('n', 1))), radius: num('r', 250),
          before: num('b', 2), after: AFTER.includes(g('a') ?? '') ? g('a')! : '1', changes: g('ch') === '1',
        }
        return { from, shared: { tab, match } }
      }
    }
  } catch {
    return { from, shared: null }   // an airport that doesn't exist (any more)
  }
}

/** Which tab is open, and who to tell that a search was made on it. */
export const SearchContext = createContext<{ active: string; made: (tab: string) => void }>({ active: '', made: () => {} })

/** "Share": the phone's share sheet, otherwise the link is copied. */
export function ShareButton({ url, title }: { url: () => string | null; title: string }) {
  const [done, setDone] = useState('')
  const { active, made } = useContext(SearchContext)
  const hash = new URL(url() ?? location.href).hash
  // the search of the open tab is also the address of the page (replaced, so "back" still leaves the page)
  useEffect(() => {
    if (!hash.startsWith(`#/${active}?`)) return
    if (location.hash !== hash) history.replaceState(null, '', location.pathname + location.search + hash)
    made(active)
  }, [hash, active, made])
  const click = async () => {
    const u = url()
    if (!u) return
    if (navigator.share && matchMedia('(pointer: coarse)').matches) {
      try { await navigator.share({ title, url: u }); return } catch { /* closed – fall back to copying */ }
    }
    try { await navigator.clipboard.writeText(u) } catch { window.prompt(t('Copy this link:', 'Skopiuj ten link:'), u); return }
    setDone(t('Link copied', 'Link skopiowany'))
    setTimeout(() => setDone(''), 2500)
  }
  return (
    <span className="share">
      <button type="button" className="btn" onClick={click}><ShareIcon size={16} /> {t('Share this search', 'Udostępnij wyszukiwanie')}</button>
      {done && <span role="status" className="small muted">{done}</span>}
    </span>
  )
}
