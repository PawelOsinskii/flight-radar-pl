import { useMemo, useState } from 'react'
import { api } from './api'
import { dealPercent, isoDate, longDay, nextSaturday, pln, today } from './format'
import { DealCard } from './FareRow'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Calendar, Hourglass, Tag } from './icons'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Fare, Origin } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'

type Sort = 'cheap' | 'deal' | 'az' | 'time'
const city = (f: Fare) => f.to.city || f.to.name

/** "One day": every departure that day, as deal cards – cheapest or biggest deal first. */
export function DayView({ origin, onPrices, initial }: { origin: Origin; onPrices: (to: Airport) => void; initial?: { date: string; max: string } }) {
  const [date, setDate] = useState(initial?.date ?? nextSaturday())
  const [maxPrice, setMaxPrice] = useState(initial?.max ?? '')
  const [place, setPlace] = useState<Place>(anyPlace)
  const [sort, setSort] = useStored<Sort>('day-sort', 'cheap')
  const [view, setView] = useStored<'list' | 'map'>('day-view', 'list')
  const { data, error, loading } = usePolling(date ? `${origin.airport.iata}:${origin.only}:${date}` : null, () => api.day(origin, date))

  const priced = useMemo(() => (data?.fares ?? []).filter(f => !maxPrice || (f.pln ?? Infinity) <= Number(maxPrice)), [data, maxPrice])
  const shown = useMemo(() => {
    const list = priced.filter(f => matches(place, f.to.country))
    const deal = (f: Fare) => dealPercent(f.pln, f.rating.median) ?? -999
    return list.sort(sort === 'deal' ? (a, b) => deal(b) - deal(a)
      : sort === 'az' ? (a, b) => city(a).localeCompare(city(b), 'en')
      : sort === 'time' ? (a, b) => a.departure.localeCompare(b.departure)
      : (a, b) => (a.pln ?? 1e9) - (b.pln ?? 1e9))
  }, [priced, place, sort])

  const points: MapPoint[] = useMemo(() => {
    const cheapest = new Map<string, Fare>()
    for (const f of shown) if (!cheapest.has(f.to.iata) || (f.pln ?? 1e9) < (cheapest.get(f.to.iata)!.pln ?? 1e9)) cheapest.set(f.to.iata, f)
    return [...cheapest.values()].map(f => ({
      airport: f.to, color: f.color, label: pln(f.pln), onClick: () => onPrices(f.to),
      title: `${city(f)} · ${f.airlineName} · ${pln(f.pln)}`,
    }))
  }, [shown, onPrices])

  return (
    <>
      <div className="search-row">
        <label className="field"><span><Calendar size={16} /> Departure date</span>
          <input type="date" value={date} min={isoDate(today())} onChange={e => setDate(e.target.value)} aria-label="Departure date" />
        </label>
        <label className="field"><span><Tag size={16} /> Max price (PLN)</span>
          <input type="number" min={0} step={50} value={maxPrice} placeholder="no limit" onChange={e => setMaxPrice(e.target.value)} aria-label="Max price (PLN)" />
        </label>
        <ShareButton title={`Flights on ${longDay(date)}`} url={() => (date ? shareUrl(origin, { tab: 'day', date, max: maxPrice }) : null)} />
      </div>
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">Looking for flights on {longDay(date)}…</p>}
      {data && (
        <>
          <PlaceFilter value={place} onChange={setPlace} countryCodes={priced.map(f => f.to.country)} />
          <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
            sorts={[['cheap', 'Cheapest first'], ['deal', 'Best deal first'], ['az', 'City A–Z'], ['time', 'Departure time']]}>
            <p className="summary"><b>{shown.length}</b> flights on {longDay(data.date)} from {data.airports.map(a => a.iata).join(' + ')}</p>
          </Toolbar>
          {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> Fetching live Wizz Air prices and price calendars for the ratings – {data.pending} left. Until then Wizz Air shows prices seen on Aviasales.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {view === 'map' && <MapView origins={data.airports} points={points} />}
          {view === 'list' && (
            <ul className="cards" aria-label="Flights">
              {shown.map(f => <DealCard key={`${f.airline}${f.from.iata}${f.to.iata}${f.departure}`} f={f} onPrices={() => onPrices(f.to)} />)}
            </ul>
          )}
          {shown.length === 0 && data.pending === 0 && <p className="muted">No flights match the filters.</p>}
        </>
      )}
    </>
  )
}
