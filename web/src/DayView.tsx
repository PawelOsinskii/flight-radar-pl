import { useMemo, useState } from 'react'
import { api } from './api'
import { country, flag, isoDate, longDay, nextSaturday, pln, today } from './format'
import { FareRow } from './FareRow'
import { MapView, type MapPoint } from './MapView'
import type { Airport } from './types'
import { usePolling } from './usePolling'

/** „Dokąd w ten dzień”: wszystkie wyloty z miasta w wybranym dniu, od najtańszego. */
export function DayView({ origin, onPrices }: { origin: Airport; onPrices: (to: Airport) => void }) {
  const [date, setDate] = useState(nextSaturday())
  const [maxPrice, setMaxPrice] = useState('')
  const [countryCode, setCountry] = useState('')
  const { data, error, loading } = usePolling(date ? `${origin.iata}:${date}` : null, () => api.day(origin.iata, date))

  const shown = useMemo(() => (data?.fares ?? []).filter(f =>
    (!maxPrice || (f.pln ?? Infinity) <= Number(maxPrice)) && (!countryCode || f.to.country === countryCode)), [data, maxPrice, countryCode])

  const countries = useMemo(() => [...new Set((data?.fares ?? []).map(f => f.to.country))]
    .sort((a, b) => country(a).localeCompare(country(b), 'pl')), [data])

  const points: MapPoint[] = useMemo(() => {
    const cheapest = new Map<string, (typeof shown)[number]>()
    for (const f of shown) if (!cheapest.has(f.to.iata)) cheapest.set(f.to.iata, f)
    return [...cheapest.values()].map(f => ({
      airport: f.to, color: f.color, label: pln(f.pln), onClick: () => onPrices(f.to),
      title: `${f.to.city} · ${f.airlineName} · ${pln(f.pln)}`,
    }))
  }, [shown, onPrices])

  return (
    <>
      <div className="filters">
        <label>Dzień wylotu
          <input type="date" value={date} min={isoDate(today())} onChange={e => setDate(e.target.value)} aria-label="Dzień wylotu" />
        </label>
        <label>Najwyżej (zł)
          <input type="number" min={0} step={50} value={maxPrice} placeholder="bez limitu" onChange={e => setMaxPrice(e.target.value)} aria-label="Najwyżej (zł)" />
        </label>
        <label>Kraj
          <select value={countryCode} onChange={e => setCountry(e.target.value)} aria-label="Kraj">
            <option value="">wszystkie</option>
            {countries.map(c => <option key={c} value={c}>{flag(c)} {country(c)}</option>)}
          </select>
        </label>
      </div>
      {error && <p className="error">{error}</p>}
      {loading && <p className="muted">Szukam lotów na {longDay(date)}…</p>}
      {data && (
        <>
          <p className="summary"><b>{shown.length}</b> lotów {longDay(data.date)} z {data.airports.map(a => a.iata).join(' + ')}</p>
          {data.pending > 0 && <p className="progress" role="status">⏳ Dociągam ceny Wizz Air i kalendarze cen Ryanair (do oceny „dobra cena / drogo”) – zostało {data.pending}. Pierwszy raz w miesiącu trwa to 1–2 min, potem od razu.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          <MapView origins={data.airports} points={points} />
          <ul className="fares" aria-label="Loty">
            {shown.map(f => <FareRow key={`${f.airline}${f.from.iata}${f.to.iata}${f.departure}`} f={f} onPrices={() => onPrices(f.to)} />)}
          </ul>
          {shown.length === 0 && data.pending === 0 && <p className="muted">Brak lotów spełniających warunki.</p>}
        </>
      )}
    </>
  )
}
