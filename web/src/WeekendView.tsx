import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { country, day, flag, pln, time } from './format'
import { linkLabel, Times } from './FareRow'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Fare, WeekendWindow } from './types'
import { usePolling } from './usePolling'

const when = (f: Fare) => `${day(f.departure)} ${f.times && f.times.length > 1 ? '' : time(f.departure)}`.trim()

/** Weekend anywhere: out on Fri/Sat, back on Sun/Mon – also mixing airlines. */
export function WeekendView({ origin, onPrices }: { origin: Airport; onPrices: (to: Airport) => void }) {
  const [weekends, setWeekends] = useState<WeekendWindow[]>([])
  const [friday, setFriday] = useState('')
  const [minHours, setMinHours] = useState(24)
  const [maxPrice, setMaxPrice] = useState('')

  useEffect(() => {
    api.weekends().then(w => { setWeekends(w); setFriday(f => f || w[0]?.friday || '') }).catch(() => setWeekends([]))
  }, [])

  const { data, error, loading } = usePolling(friday ? `${origin.iata}:${friday}:${minHours}` : null,
    () => api.weekend(origin.iata, friday, minHours))

  const trips = useMemo(() => (data?.trips ?? []).filter(t => !maxPrice || t.totalPln <= Number(maxPrice)), [data, maxPrice])

  const points: MapPoint[] = useMemo(() => trips.map(t => ({
    airport: t.out.to, color: t.out.airline === t.back.airline ? t.out.color : '#7c3aed', label: pln(t.totalPln),
    title: `${t.out.to.city}: ${pln(t.totalPln)} return`, onClick: () => onPrices(t.out.to),
  })), [trips, onPrices])

  return (
    <>
      <div className="chips" role="group" aria-label="Weekend">
        {weekends.map(w => (
          <button key={w.friday} type="button" className={w.friday === friday ? 'active' : ''} onClick={() => setFriday(w.friday)}>
            {day(w.friday)} – {day(w.monday)}
          </button>
        ))}
      </div>
      <div className="filters">
        <label>Time there at least
          <select value={minHours} onChange={e => setMinHours(Number(e.target.value))} aria-label="Time there at least">
            <option value={6}>6 hours</option>
            <option value={24}>1 day</option>
            <option value={36}>1.5 days</option>
            <option value={48}>2 days</option>
          </select>
        </label>
        <label>Total max (PLN)
          <input type="number" min={0} step={50} value={maxPrice} placeholder="no limit" onChange={e => setMaxPrice(e.target.value)} aria-label="Total max (PLN)" />
        </label>
      </div>
      {error && <p className="error">{error}</p>}
      {loading && <p className="muted">Looking for weekend trips…</p>}
      {data && (
        <>
          <p className="summary"><b>{trips.length}</b> cities for the weekend {day(data.weekend.friday)} – {day(data.weekend.monday)}:
            out Fri/Sat from {data.airports.map(a => a.iata).join(' + ')}, back Sun/Mon</p>
          {data.pending > 0 && <p className="progress" role="status">⏳ Fetching Wizz Air prices – {data.pending} routes left.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          <MapView origins={data.airports} points={points} />
          <ul className="fares" aria-label="Trips">
            {trips.map(t => (
              <li key={t.out.to.iata} className="fare trip">
                <div className="fare-main">
                  <b>{flag(t.out.to.country)} {t.out.to.city || t.out.to.name} <small>{country(t.out.to.country)}</small></b>
                  <div className="small">🛫 out: {when(t.out)} · <span className="badge" style={{ borderColor: t.out.color }}>{t.out.airlineName}</span> <Times f={t.out} /> · {pln(t.out.pln)}</div>
                  <div className="small">🛬 back: {when(t.back)} · <span className="badge" style={{ borderColor: t.back.color }}>{t.back.airlineName}</span> <Times f={t.back} /> · {pln(t.back.pln)}</div>
                  <div className="small muted">about {Math.round(t.hoursThere)} h there</div>
                </div>
                <div className="fare-side">
                  <span className="price total"><b>{pln(t.totalPln)}</b><small>return</small></span>
                  {t.returnLink
                    ? <a href={t.returnLink} target="_blank" rel="noreferrer">{linkLabel(t.out).replace('Book on', 'Book return on')}</a>
                    : <>
                        <a href={t.out.link} target="_blank" rel="noreferrer">Outbound: {linkLabel(t.out).replace('Book on ', '').replace('Check on ', '')}</a>
                        <a href={t.back.link} target="_blank" rel="noreferrer">Return: {linkLabel(t.back).replace('Book on ', '').replace('Check on ', '')}</a>
                      </>}
                  <button type="button" className="link" onClick={() => onPrices(t.out.to)}>Price calendar →</button>
                </div>
              </li>
            ))}
          </ul>
          {trips.length === 0 && data.pending === 0 && <p className="muted">No trips match the filters.</p>}
        </>
      )}
    </>
  )
}
