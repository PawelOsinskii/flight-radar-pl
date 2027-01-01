import { useSyncExternalStore } from 'react'
import type { Fare } from './types'
import { lang, t } from './i18n'

/**
 * Watched flights – kept only in this browser (localStorage), no account needed.
 * The server is asked for today's prices of all of them at once (POST /api/watch); each check adds a point to the history.
 */
export type WatchLeg = { airline: string; from: string; to: string; departure: string; flightNumber: string | null }
export type WatchPoint = { at: string; pln: number }
/** stale – the airline didn't answer this time; the last known price is kept */
export type LegNow = { state: 'ok' | 'gone' | 'past' | 'unknown'; exact: boolean; fare: Fare | null; stale?: boolean }
export type Watch = {
  id: string
  title: string
  legs: WatchLeg[]
  /** the flights as they were when added – shown until the first check */
  fares: Fare[]
  addedAt: string
  addedPln: number
  history: WatchPoint[]
  checkedAt: string | null
  now: LegNow[] | null
  /** the language the names came in */
  lang?: string
}

const KEY = 'watches-v1'
export const CHECK_EVERY_MS = 3 * 60 * 60 * 1000
const MAX_POINTS = 60
const MAX_WATCHES = 30

const family = (a: string) => (['FR', 'RK', 'AL', 'OE'].includes(a) ? 'FR' : ['W6', 'W4', 'W9'].includes(a) ? 'W6' : a)
/** One key per watched combination of flights – the same flights added twice are one watch. */
export const watchId = (legs: WatchLeg[]) => legs.map(l => `${family(l.airline)}:${l.from}:${l.to}:${l.departure.slice(0, 16)}`).join('|')

/** Wizz Air day prices with several departures carry only the date; one departure – its exact time. */
export const legOf = (f: Fare): WatchLeg => ({
  airline: f.airline, from: f.from.iata, to: f.to.iata, flightNumber: f.flightNumber,
  departure: f.times?.length === 1 ? `${f.departure.slice(0, 10)}T${f.times[0]}:00` : f.departure,
})

function read(): Watch[] {
  try { const v = JSON.parse(localStorage.getItem(KEY) ?? '[]'); return Array.isArray(v) ? v : [] } catch { return [] }
}
let list: Watch[] = read()
const listeners = new Set<() => void>()
function save(next: Watch[]) {
  list = next
  try { localStorage.setItem(KEY, JSON.stringify(next)) } catch { /* full or private mode – kept for this visit only */ }
  listeners.forEach(l => l())
}
// another tab changed the list
if (typeof window !== 'undefined') window.addEventListener('storage', e => { if (e.key === KEY) { list = read(); listeners.forEach(l => l()) } })

export const watches = {
  all: () => list,
  has: (id: string) => list.some(w => w.id === id),
  add(title: string, fares: Fare[]): string | null {
    const legs = fares.map(legOf)
    const id = watchId(legs)
    if (list.some(w => w.id === id)) return null
    if (list.length >= MAX_WATCHES) return t(`You can watch up to ${MAX_WATCHES} flights – remove one first.`, `Możesz obserwować najwyżej ${MAX_WATCHES} lotów – najpierw usuń jeden.`)
    const pln = fares.reduce((s, f) => s + (f.pln ?? 0), 0)
    const at = new Date().toISOString()
    save([{ id, title, legs, fares, addedAt: at, addedPln: pln, history: [{ at, pln }], checkedAt: null, now: null, lang }, ...list])
    return null
  },
  remove: (id: string) => save(list.filter(w => w.id !== id)),
  /** Today's price and the state of every leg; null price – a leg is gone or flown. */
  price: (w: Watch): number | null =>
    !w.now ? w.addedPln : w.now.every(n => n.state === 'ok' && n.fare?.pln != null) ? w.now.reduce((s, n) => s + n.fare!.pln!, 0) : null,
  /** Watches whose flights have all been flown. */
  flown: (w: Watch, todayIso: string) => w.legs.every(l => l.departure.slice(0, 10) < todayIso),
  due: (now = Date.now()) => list.some(w => !w.checkedAt || w.lang !== lang || now - Date.parse(w.checkedAt) > CHECK_EVERY_MS),
  /** Puts the server's answers in, adds a history point (a changed price, or a day since the last point) and drops flown trips. */
  update(answers: Map<string, LegNow>, todayIso: string, nowIso = new Date().toISOString()) {
    save(list.filter(w => !watches.flown(w, todayIso)).map(w => {
      const now = w.legs.map((l, i): LegNow => {
        const a = answers.get(legKey(l)) ?? { state: 'unknown', exact: false, fare: null }
        if (a.state !== 'unknown') return a
        const before = w.now?.[i]
        return before?.state === 'ok' ? { ...before, stale: true } : { state: 'ok', exact: false, fare: w.fares[i], stale: true }
      })
      const next: Watch = { ...w, now, checkedAt: nowIso, lang }
      const p = watches.price(next)
      const last = w.history[w.history.length - 1]
      if (p != null && (!last || Math.round(last.pln) !== Math.round(p) || Date.parse(nowIso) - Date.parse(last.at) > 24 * 3600_000))
        next.history = [...w.history, { at: nowIso, pln: p }].slice(-MAX_POINTS)
      return next
    }))
  },
  subscribe: (l: () => void) => { listeners.add(l); return () => { listeners.delete(l) } },
}

export const legKey = (l: WatchLeg) => `${l.airline}:${l.from}:${l.to}:${l.departure.slice(0, 16)}:${l.flightNumber ?? ''}`

export function useWatches() {
  return useSyncExternalStore(watches.subscribe, watches.all)
}

/** "Warsaw → Milan" in the language of the page, once its prices were checked in it; a match keeps the name it was added with. */
export const titleOf = (w: Watch): string => {
  const ends = (l: Fare[], sep: string) => `${l[0].from.city || l[0].from.iata}${sep}${l[0].to.city || l[0].to.iata}`
  const sep = [' → ', ' ⇄ '].find(x => w.title === ends(w.fares, x))
  const first = w.now?.[0]?.fare
  return sep && first ? ends([first], sep) : w.title
}

/** Lowest price seen since it was added. */
export const lowest = (w: Watch) => Math.min(...w.history.map(h => h.pln))
