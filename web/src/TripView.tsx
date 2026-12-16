import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { addDays, ago, day, isoDate, pln, today } from './format'
import { CompareLinks, linkLabel } from './FareRow'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Calendar, Clock, External, Hourglass, Landing, Tag, TakeOff } from './icons'
import { MapView, type MapPoint } from './MapView'
import { LegRow, Pass, PassRoute } from './Pass'
import type { Airport, Fare, Origin, Trip, TripWindow } from './types'
import { usePolling } from './usePolling'
import { WatchStar } from './Watched'
import { ShareButton, shareUrl } from './share'

type Sort = 'cheap' | 'az' | 'long'
const same = (a: TripWindow | null, b: TripWindow) => !!a && a.outFrom === b.outFrom && a.outTo === b.outTo && a.backFrom === b.backFrom && a.backTo === b.backTo

/** "Trip": out between two dates, back between two dates – weekends are suggestions, any dates can be typed in. */
export function TripView({ origin, onPrices, initial }: {
  origin: Origin; onPrices: (to: Airport) => void; initial?: { w: TripWindow; minHours: number; max: string }
}) {
  const [presets, setPresets] = useState<TripWindow[]>([])
  const [w, setW] = useState<TripWindow | null>(initial?.w ?? null)
  const [minHours, setMinHours] = useState(initial?.minHours ?? 24)
  const [maxPrice, setMaxPrice] = useState(initial?.max ?? '')
  const [place, setPlace] = useState<Place>(anyPlace)
  const [sort, setSort] = useStored<Sort>('trip-sort', 'cheap')
  const [view, setView] = useStored<'list' | 'map'>('trip-view', 'list')

  useEffect(() => {
    api.weekends().then(p => { setPresets(p); setW(x => x ?? p[0] ?? null) }).catch(() => setPresets([]))
  }, [])

  const set = (k: keyof TripWindow, v: string) => setW(x => {
    if (!x || !v) return x
    const n = { ...x, [k]: v }
    // keep the ranges in order while typing: the end follows the start, the return never before the outbound
    if (k === 'outFrom' && n.outTo < v) n.outTo = v
    if (k === 'backFrom' && n.backTo < v) n.backTo = v
    if (k === 'outFrom' && n.backFrom < v) { n.backFrom = addDays(v, 2); if (n.backTo < n.backFrom) n.backTo = n.backFrom }
    return n
  })

  const key = w ? `${origin.airport.iata}:${origin.only}:${w.outFrom}:${w.outTo}:${w.backFrom}:${w.backTo}:${minHours}` : null
  const { data, error, loading } = usePolling(key, () => api.trip(origin, w!, minHours))

  const priced = useMemo(() => (data?.trips ?? []).filter(t => !maxPrice || t.totalPln <= Number(maxPrice)), [data, maxPrice])
  const trips = useMemo(() => {
    const city = (t: Trip) => t.out.to.city || t.out.to.name
    return priced.filter(t => matches(place, t.out.to.country)).sort(
      sort === 'az' ? (a, b) => city(a).localeCompare(city(b), 'en') : sort === 'long' ? (a, b) => b.hoursThere - a.hoursThere : (a, b) => a.totalPln - b.totalPln)
  }, [priced, place, sort])

  const points: MapPoint[] = useMemo(() => trips.map(t => ({
    airport: t.out.to, color: t.out.airline === t.back.airline ? t.out.color : '#7c3aed', label: pln(t.totalPln),
    title: `${t.out.to.city}: ${pln(t.totalPln)} return`, onClick: () => onPrices(t.out.to),
  })), [trips, onPrices])

  const min = isoDate(today())
  return (
    <>
      <div className="chips" role="group" aria-label="Suggested weekends">
        {presets.map(p => (
          <button key={p.outFrom} type="button" className="chip" aria-pressed={same(w, p)} onClick={() => setW(p)}>
            {day(p.outFrom)} – {day(p.backTo)}
          </button>
        ))}
      </div>
      {w && (
        <div className="search-row">
          <fieldset className="range">
            <legend><TakeOff size={16} /> Outbound between</legend>
            <input type="date" value={w.outFrom} min={min} onChange={e => set('outFrom', e.target.value)} aria-label="Outbound from" />
            <span>and</span>
            <input type="date" value={w.outTo} min={w.outFrom} onChange={e => set('outTo', e.target.value)} aria-label="Outbound to" />
          </fieldset>
          <fieldset className="range">
            <legend><Landing size={16} /> Return between</legend>
            <input type="date" value={w.backFrom} min={w.outFrom} onChange={e => set('backFrom', e.target.value)} aria-label="Return from" />
            <span>and</span>
            <input type="date" value={w.backTo} min={w.backFrom} onChange={e => set('backTo', e.target.value)} aria-label="Return to" />
          </fieldset>
          <label className="field"><span><Clock size={16} /> Time there at least</span>
            <select value={minHours} onChange={e => setMinHours(Number(e.target.value))} aria-label="Time there at least">
              <option value={6}>6 hours</option><option value={24}>1 day</option><option value={36}>1.5 days</option>
              <option value={48}>2 days</option><option value={72}>3 days</option><option value={120}>5 days</option>
            </select>
          </label>
          <label className="field"><span><Tag size={16} /> Total max (PLN)</span>
            <input type="number" min={0} step={50} value={maxPrice} placeholder="no limit" onChange={e => setMaxPrice(e.target.value)} aria-label="Total max (PLN)" />
          </label>
          <ShareButton title="Trips" url={() => shareUrl(origin, { tab: 'trip', w, minHours, max: maxPrice })} />
        </div>
      )}
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">Looking for trips…</p>}
      {data && (
        <>
          <PlaceFilter value={place} onChange={setPlace} countryCodes={priced.map(t => t.out.to.country)} />
          <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
            sorts={[['cheap', 'Cheapest first'], ['az', 'City A–Z'], ['long', 'Longest stay']]}>
            <p className="summary"><b>{trips.length}</b> {trips.length === 1 ? 'city' : 'cities'}: out {day(data.window.outFrom)}–{day(data.window.outTo)},
              back {day(data.window.backFrom)}–{day(data.window.backTo)} from {data.airports.map(a => a.iata).join(' + ')}</p>
          </Toolbar>
          {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> Fetching Wizz Air prices – {data.pending} routes left.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {view === 'map' && <MapView origins={data.airports} points={points} />}
          {view === 'list' && (
            <ul className="cards" aria-label="Trips">
              {trips.map(t => <TripCard key={t.out.to.iata} t={t} onPrices={onPrices} />)}
            </ul>
          )}
          {trips.length === 0 && data.pending === 0 && <EmptyTrips total={data.trips.length} priced={priced.length} minHours={minHours} />}
        </>
      )}
    </>
  )
}

function TripCard({ t, onPrices }: { t: Trip; onPrices: (to: Airport) => void }) {
  const short = (f: Fare) => linkLabel(f).replace('Book on ', '').replace('Check on ', '')
  return (
    <Pass tone="trip" label={t.out.to.city || t.out.to.name}
      main={<>
        <div className="pass-head"><span>Return trip</span><span className="muted">about {Math.round(t.hoursThere)} h there</span></div>
        <PassRoute from={t.out.from} to={t.out.to} />
        <div className="pass-legs">
          <LegRow k="Out" f={t.out} price={t.pricedTogether ? undefined : pln(t.out.pln)} />
          <LegRow k="Back" f={t.back} price={t.pricedTogether ? undefined : pln(t.back.pln)} />
        </div>
        {t.pricedTogether && <p className="small muted" title="The price of a return ticket from a recent Aviasales search – check it on the airline's site or Google Flights.">
          Return ticket seen on Aviasales {ago(t.out.fetchedAtUtc)} – the price may have changed.</p>}
        {/* Google Flights is the main button already */}
        <CompareLinks links={t.compare?.filter(l => !t.returnLink.startsWith('https://www.google.com') || l.name !== 'Google Flights') ?? null} />
      </>}
      stub={<>
        <small className="stub-k">Return, total</small>
        <b className="price-big">{pln(t.totalPln)}</b>
        {t.returnLink
          ? <a className="btn primary" href={t.returnLink} target="_blank" rel="noreferrer">{t.pricedTogether && !/ryanair|wizzair/.test(t.returnLink) ? 'Check return on Google Flights' : linkLabel(t.out).replace('Book on', 'Book return on')} <External size={15} /></a>
          : <>
              <a className="btn primary" href={t.out.link} target="_blank" rel="noreferrer">Out: {short(t.out)} <External size={15} /></a>
              <a className="btn primary" href={t.back.link} target="_blank" rel="noreferrer">Back: {short(t.back)} <External size={15} /></a>
            </>}
        <WatchStar fares={[t.out, t.back]} title={`${t.out.from.city || t.out.from.iata} ⇄ ${t.out.to.city || t.out.to.iata}`} />
        <button type="button" className="btn" onClick={() => onPrices(t.out.to)}><Calendar size={15} /> Price calendar</button>
      </>} />
  )
}

/** Why the list is empty – and what to change. */
function EmptyTrips({ total, priced, minHours }: { total: number; priced: number; minHours: number }) {
  if (total > 0 && priced === 0) return <p className="note">All {total} trips cost more than your total max – raise the limit or clear it.</p>
  if (total > 0) return <p className="note">{total} trips found, but none in the picked continents or countries – clear the filters above.</p>
  return (
    <div className="note">
      <b>No return flights for these days.</b> Nobody flies there and back from here directly in this window{minHours > 6 ? ` with at least ${minHours >= 24 ? `${minHours / 24} day${minHours > 24 ? 's' : ''}` : `${minHours} hours`} there` : ''}. Try:
      <ul>
        {minHours > 6 && <li>a shorter time there,</li>}
        <li>one more day for the outbound or the return,</li>
        <li>another weekend from the suggestions, or the whole city instead of one airport.</li>
      </ul>
    </div>
  )
}
