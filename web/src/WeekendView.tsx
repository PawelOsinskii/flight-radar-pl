import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { country, day, flag, pln, time } from './format'
import { linkLabel, Times } from './FareRow'
import { MapView, type MapPoint } from './MapView'
import type { Airport, Fare, WeekendWindow } from './types'
import { usePolling } from './usePolling'

const when = (f: Fare) => `${day(f.departure)} ${f.times && f.times.length > 1 ? '' : time(f.departure)}`.trim()

/** Weekend gdziekolwiek: tam w pt/sob, z powrotem w nd/pon – także różnymi liniami. */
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
    title: `${t.out.to.city}: ${pln(t.totalPln)} w obie strony`, onClick: () => onPrices(t.out.to),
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
        <label>Na miejscu co najmniej
          <select value={minHours} onChange={e => setMinHours(Number(e.target.value))} aria-label="Na miejscu co najmniej">
            <option value={6}>6 godzin</option>
            <option value={24}>1 dzień</option>
            <option value={36}>1,5 dnia</option>
            <option value={48}>2 dni</option>
          </select>
        </label>
        <label>Razem najwyżej (zł)
          <input type="number" min={0} step={50} value={maxPrice} placeholder="bez limitu" onChange={e => setMaxPrice(e.target.value)} aria-label="Razem najwyżej (zł)" />
        </label>
      </div>
      {error && <p className="error">{error}</p>}
      {loading && <p className="muted">Szukam weekendowych wyjazdów…</p>}
      {data && (
        <>
          <p className="summary"><b>{trips.length}</b> miast na weekend {day(data.weekend.friday)} – {day(data.weekend.monday)}:
            wylot pt/sob z {data.airports.map(a => a.iata).join(' + ')}, powrót nd/pon</p>
          {data.pending > 0 && <p className="progress" role="status">⏳ Dociągam ceny Wizz Air – zostało {data.pending} tras.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          <MapView origins={data.airports} points={points} />
          <ul className="fares" aria-label="Wyjazdy">
            {trips.map(t => (
              <li key={t.out.to.iata} className="fare trip">
                <div className="fare-main">
                  <b>{flag(t.out.to.country)} {t.out.to.city || t.out.to.name} <small>{country(t.out.to.country)}</small></b>
                  <div className="small">🛫 tam: {when(t.out)} · <span className="badge" style={{ borderColor: t.out.color }}>{t.out.airlineName}</span> <Times f={t.out} /> · {pln(t.out.pln)}</div>
                  <div className="small">🛬 powrót: {when(t.back)} · <span className="badge" style={{ borderColor: t.back.color }}>{t.back.airlineName}</span> <Times f={t.back} /> · {pln(t.back.pln)}</div>
                  <div className="small muted">na miejscu ok. {Math.round(t.hoursThere)} h</div>
                </div>
                <div className="fare-side">
                  <span className="price total"><b>{pln(t.totalPln)}</b><small>w obie strony</small></span>
                  {t.returnLink
                    ? <a href={t.returnLink} target="_blank" rel="noreferrer">{linkLabel(t.out).replace('Kup', 'Kup w obie strony')}</a>
                    : <>
                        <a href={t.out.link} target="_blank" rel="noreferrer">Lot tam: {linkLabel(t.out).replace('Kup na ', '').replace('Sprawdź w ', '')}</a>
                        <a href={t.back.link} target="_blank" rel="noreferrer">Powrót: {linkLabel(t.back).replace('Kup na ', '').replace('Sprawdź w ', '')}</a>
                      </>}
                  <button type="button" className="link" onClick={() => onPrices(t.out.to)}>Kalendarz cen →</button>
                </div>
              </li>
            ))}
          </ul>
          {trips.length === 0 && data.pending === 0 && <p className="muted">Brak wyjazdów spełniających warunki.</p>}
        </>
      )}
    </>
  )
}
