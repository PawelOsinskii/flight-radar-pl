import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { country, day } from './format'
import { Flag } from './Flag'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Arrow } from './icons'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Destination, Origin, RoutesResult } from './types'

const MIXED = '#7c3aed'
type Sort = 'az' | 'near' | 'country'

/** "Explore": every direct destination from the city (or one airport) – tiles A–Z or a map, filtered by continents and countries. */
export function RoutesView({ origin, onPrices }: { origin: Origin; onPrices: (to: Airport) => void }) {
  const [data, setData] = useState<RoutesResult | null>(null)
  const [error, setError] = useState('')
  const [place, setPlace] = useState<Place>(anyPlace)
  const [airline, setAirline] = useState('')
  const [sort, setSort] = useStored<Sort>('explore-sort', 'az')
  const [view, setView] = useStored<'list' | 'map'>('explore-view', 'list')
  const key = `${origin.airport.iata}:${origin.only}`

  useEffect(() => {
    let stop = false   // a slow answer for the previous airport must not overwrite the new one
    setData(null); setError(''); setAirline('')
    api.routes(origin).then(d => { if (!stop) setData(d) }).catch(e => { if (!stop) setError(e.message) })
    return () => { stop = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [key])

  const airlines = useMemo(() => {
    const m = new Map<string, { n: number; color: string }>()
    for (const d of data?.destinations ?? [])
      for (const a of new Map(d.airlines.map(x => [x.name, x])).values()) m.set(a.name, { n: (m.get(a.name)?.n ?? 0) + 1, color: a.color })
    return [...m].sort((a, b) => b[1].n - a[1].n)
  }, [data])

  const byAirline = useMemo(() => (data?.destinations ?? []).filter(d => !airline || d.airlines.some(a => a.name === airline)), [data, airline])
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

  if (error) return <p className="error">{error}</p>
  if (!data) return <p className="loading">Looking for routes from {origin.airport.city}…</p>

  return (
    <>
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
        <p className="summary"><b>{shown.length}</b> {shown.length === 1 ? 'destination' : 'destinations'} direct from {data.airports.map(a => a.iata).join(' + ')}</p>
      </Toolbar>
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
        <Flag code={d.airport.country} big />
        <span className="tile-text">
          <b>{d.airport.city || d.airport.name}</b>
          <small>{country(d.airport.country)} · {d.airport.iata} · {d.km.toLocaleString('en-GB')} km</small>
          <span className="tile-airlines">
            {names.map(a => <span key={a.name} className="airline"><i style={{ background: a.color }} />{a.name}</span>)}
          </span>
          {since && <span className="new">New route from {day(since)}</span>}
        </span>
        <Arrow size={18} />
      </button>
    </li>
  )
}
