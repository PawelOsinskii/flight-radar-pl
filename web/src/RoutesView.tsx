import { useMemo, useState } from 'react'
import { api } from './api'
import { country, day, monthName, months, pln } from './format'
import { Flag } from './Flag'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Arrow, Calendar, Hourglass } from './icons'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Destination, Origin } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'

const MIXED = '#7c3aed'
type Sort = 'az' | 'near' | 'country'

/** "Explore": every direct destination from the city (or one airport) – tiles A–Z or a map, filtered by continents and countries. */
export function RoutesView({ origin, onPrices, initial }: { origin: Origin; onPrices: (to: Airport) => void; initial?: { month: string } }) {
  const [place, setPlace] = useState<Place>(anyPlace)
  const [airline, setAirline] = useState('')
  const [month, setMonth] = useState(initial?.month ?? '')   // '' – any time
  const [sort, setSort] = useStored<Sort>('explore-sort', 'az')
  const [view, setView] = useStored<'list' | 'map'>('explore-view', 'list')
  // usePolling starts again for a new key – a slow answer for the previous airport can't overwrite the new one
  const { data, error } = usePolling(`${origin.airport.iata}:${origin.only}:${month}`, () => api.routes(origin, month))

  // with a month: what flies then; other airlines' routes not seen that month go to a separate list
  const inMonth = useMemo(() => (data?.destinations ?? []).filter(d => !d.inMonth || d.inMonth === 'yes'), [data])
  const unsure = useMemo(() => (data?.destinations ?? []).filter(d => d.inMonth === 'unknown'), [data])
  const none = (data?.destinations ?? []).filter(d => d.inMonth === 'no').length
  const airlines = useMemo(() => {
    const m = new Map<string, { n: number; color: string }>()
    for (const d of inMonth)
      for (const a of new Map(d.airlines.map(x => [x.name, x])).values()) m.set(a.name, { n: (m.get(a.name)?.n ?? 0) + 1, color: a.color })
    return [...m].sort((a, b) => b[1].n - a[1].n)
  }, [inMonth])

  const byAirline = useMemo(() => inMonth.filter(d => !airline || d.airlines.some(a => a.name === airline)), [inMonth, airline])
  const shown = useMemo(() => {
    const list = byAirline.filter(d => matches(place, d.airport.country))
    const city = (d: Destination) => d.airport.city || d.airport.name
    return list.sort(sort === 'near' ? (a, b) => a.km - b.km
      : sort === 'country' ? (a, b) => country(a.airport.country).localeCompare(country(b.airport.country), 'en') || city(a).localeCompare(city(b), 'en')
      : (a, b) => city(a).localeCompare(city(b), 'en'))
  }, [byAirline, place, sort])

  const points: MapPoint[] = useMemo(() => shown.map(d => {
    const names = [...new Set(d.airlines.map(a => a.name))]
    return {
      airport: d.airport, color: names.length > 1 ? MIXED : d.airlines[0].color,
      title: `${d.airport.city} (${d.airport.iata}) · ${d.km} km<br>${d.airlines.map(a => `${a.name} from ${a.from}`).join('<br>')}`,
      onClick: () => onPrices(d.airport),
    }
  }), [shown, onPrices])

  const monthPicker = (
    <div className="search-row">
      <label className="field"><span><Calendar size={16} /> When</span>
        <select value={month} onChange={e => setMonth(e.target.value)} aria-label="When">
          <option value="">Any time</option>
          {months().map(m => <option key={m} value={m}>{monthName(m)}</option>)}
        </select>
      </label>
      <ShareButton title={`Flights from ${origin.airport.city}`} url={() => shareUrl(origin, { tab: 'routes', month })} />
      {month && <p className="small muted">Only places with a direct flight in {monthName(month)}, with the cheapest Ryanair / Wizz Air one-way price.</p>}
    </div>
  )
  if (error) return <>{monthPicker}<p className="error">{error}</p></>
  if (!data) return <>{monthPicker}<p className="loading">Looking for routes from {origin.airport.city}…</p></>

  return (
    <>
      {monthPicker}
      <PlaceFilter value={place} onChange={setPlace} countryCodes={byAirline.map(d => d.airport.country)} />
      <div className="chips airlines" role="group" aria-label="Airline">
        <button type="button" className="chip" aria-pressed={!airline} onClick={() => setAirline('')}>All airlines</button>
        {airlines.map(([n, { n: count, color }]) => (
          <button key={n} type="button" className="chip" aria-pressed={airline === n} onClick={() => setAirline(airline === n ? '' : n)}>
            <i className="dot" style={{ background: color }} /> {n} <small>{count}</small>
          </button>
        ))}
      </div>
      <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
        sorts={[['az', 'City A–Z'], ['near', 'Nearest first'], ['country', 'By country']]}>
        <p className="summary"><b>{shown.length}</b> {shown.length === 1 ? 'destination' : 'destinations'} direct from {data.airports.map(a => a.iata).join(' + ')}
          {data.month && <> in {monthName(data.month)}{none > 0 && <span className="muted"> · {none} more without flights that month</span>}</>}</p>
      </Toolbar>
      {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> Checking Wizz Air timetables for {monthName(data.month!)} – {data.pending} left.</p>}
      {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
      {view === 'map' && (
        <>
          <MapView origins={data.airports} points={points} />
          <p className="legend small"><span><i style={{ background: MIXED }} /> several airlines</span> Click a pin to see prices.</p>
        </>
      )}
      {view === 'list' && (
        <ul className="tiles" aria-label="Destinations">
          {shown.map(d => <Tile key={d.airport.iata} d={d} onPrices={onPrices} />)}
        </ul>
      )}
      {shown.length === 0 && <p className="muted">No destinations match the filters.</p>}
      {data.month && unsure.length > 0 && (
        <details className="unsure">
          <summary>{unsure.length} more {unsure.length === 1 ? 'place' : 'places'} of other airlines – not confirmed for {monthName(data.month)}</summary>
          <p className="small muted">Ryanair and Wizz Air show all their flights; other airlines only what people searched on Aviasales recently, so these may still fly that month.</p>
          <ul className="tiles" aria-label="Not confirmed">
            {unsure.filter(d => matches(place, d.airport.country)).map(d => <Tile key={d.airport.iata} d={d} onPrices={onPrices} />)}
          </ul>
        </details>
      )}
      <p className="small muted">Ryanair and Wizz Air routes come from their sites, other airlines from recent Aviasales searches (Travelpayouts).</p>
    </>
  )
}

function Tile({ d, onPrices }: { d: Destination; onPrices: (to: Airport) => void }) {
  const names = [...new Map(d.airlines.map(a => [a.name, a])).values()]
  const since = d.airlines.find(a => a.since)?.since
  return (
    <li>
      <button type="button" className="tile" onClick={() => onPrices(d.airport)} aria-label={`${d.airport.city} – prices`}>
        <span className="tile-code" aria-hidden="true">{d.airport.iata}</span>
        <span className="tile-text">
          <b>{d.airport.city || d.airport.name}</b>
          <small className="inline"><Flag code={d.airport.country} /> {country(d.airport.country)} · {d.km.toLocaleString('en-GB')} km</small>
          <span className="tile-airlines">
            {names.map(a => <span key={a.name} className="airline"><i style={{ background: a.color }} />{a.name}</span>)}
          </span>
          {since && <span className="new">New route from {day(since)}</span>}
          {d.fromPln != null && <span className="from-price">from <b>{pln(d.fromPln)}</b> one way</span>}
        </span>
        <Arrow size={18} />
      </button>
    </li>
  )
}
