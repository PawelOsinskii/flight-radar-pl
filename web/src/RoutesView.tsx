import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { country, day, flag } from './format'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Destination, RoutesResult } from './types'

const MIXED = '#7c3aed'

/** „Dokąd stąd”: wszystkie loty bezpośrednie z miasta (oba lotniska), na mapie i na liście według krajów. */
export function RoutesView({ origin, onPrices }: { origin: Airport; onPrices: (to: Airport) => void }) {
  const [data, setData] = useState<RoutesResult | null>(null)
  const [error, setError] = useState('')
  const [countryCode, setCountry] = useState('')
  const [airline, setAirline] = useState('')

  useEffect(() => {
    setData(null); setError(''); setCountry(''); setAirline('')
    api.routes(origin.iata).then(setData).catch(e => setError(e.message))
  }, [origin.iata])

  const airlines = useMemo(() => {
    const m = new Map<string, number>()
    for (const d of data?.destinations ?? []) for (const n of new Set(d.airlines.map(a => a.name))) m.set(n, (m.get(n) ?? 0) + 1)
    return [...m].sort((a, b) => b[1] - a[1])
  }, [data])

  const shown = useMemo(() => (data?.destinations ?? []).filter(d =>
    (!countryCode || d.airport.country === countryCode) && (!airline || d.airlines.some(a => a.name === airline))), [data, countryCode, airline])

  const countries = useMemo(() => {
    const m = new Map<string, number>()
    for (const d of (data?.destinations ?? []).filter(d => !airline || d.airlines.some(a => a.name === airline)))
      m.set(d.airport.country, (m.get(d.airport.country) ?? 0) + 1)
    return [...m].sort((a, b) => country(a[0]).localeCompare(country(b[0]), 'pl'))
  }, [data, airline])

  const points: MapPoint[] = useMemo(() => shown.map(d => {
    const names = [...new Set(d.airlines.map(a => a.name))]
    return {
      airport: d.airport, color: names.length > 1 ? MIXED : d.airlines[0].color,
      title: `${d.airport.city} (${d.airport.iata}) · ${d.km} km<br>${d.airlines.map(a => `${a.name} z ${a.from}`).join('<br>')}`,
      onClick: () => onPrices(d.airport),
    }
  }), [shown, onPrices])

  if (error) return <p className="error">{error}</p>
  if (!data) return <p className="muted">Szukam połączeń z {origin.city}…</p>

  const byCountry = Map.groupBy(shown, d => d.airport.country)

  return (
    <>
      <div className="filters">
        <label>Kraj
          <select value={countryCode} onChange={e => setCountry(e.target.value)} aria-label="Kraj">
            <option value="">wszystkie ({countries.reduce((s, c) => s + c[1], 0)})</option>
            {countries.map(([c, n]) => <option key={c} value={c}>{flag(c)} {country(c)} ({n})</option>)}
          </select>
        </label>
        <label>Linia
          <select value={airline} onChange={e => setAirline(e.target.value)} aria-label="Linia">
            <option value="">wszystkie</option>
            {airlines.map(([n, c]) => <option key={n} value={n}>{n} ({c})</option>)}
          </select>
        </label>
        <p className="summary"><b>{shown.length}</b> {shown.length === 1 ? 'kierunek' : 'kierunków'} bezpośrednio
          z {data.airports.map(a => a.iata).join(' + ')}</p>
      </div>
      {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
      <MapView origins={data.airports} points={points} />
      <p className="legend small">
        {airlines.map(([n]) => {
          const c = data.destinations.flatMap(d => d.airlines).find(a => a.name === n)!.color
          return <span key={n}><i style={{ background: c }} /> {n}</span>
        })}
        <span><i style={{ background: MIXED }} /> kilka linii</span>
        <span className="muted">Kliknij kierunek, żeby zobaczyć ceny. Na razie Ryanair i Wizz Air. Nazwy miast po polsku z list linii.</span>
      </p>
      {[...byCountry].sort((a, b) => country(a[0]).localeCompare(country(b[0]), 'pl')).map(([c, list]) => (
        <section key={c} className="card">
          <h2>{flag(c)} {country(c)} <small>({list.length})</small></h2>
          <ul className="dests">
            {list.sort((a, b) => a.airport.city.localeCompare(b.airport.city, 'pl')).map(d => <DestRow key={d.airport.iata} d={d} onPrices={onPrices} />)}
          </ul>
        </section>
      ))}
    </>
  )
}

function DestRow({ d, onPrices }: { d: Destination; onPrices: (to: Airport) => void }) {
  return (
    <li>
      <div>
        <b>{d.airport.city || d.airport.name}</b> <small>{d.airport.iata} · {d.km} km</small>
        <div className="badges">
          {d.airlines.map(a => (
            <span key={a.code + a.from} className="badge" style={{ borderColor: a.color }}>
              {a.name} z {a.from}{a.since ? ` · od ${day(a.since)}` : ''}
            </span>
          ))}
        </div>
      </div>
      <button type="button" onClick={() => onPrices(d.airport)}>Ceny →</button>
    </li>
  )
}
