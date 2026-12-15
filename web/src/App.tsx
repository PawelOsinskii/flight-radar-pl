import { useCallback, useEffect, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { setToday } from './format'
import { DayView } from './DayView'
import { RoutesView } from './RoutesView'
import { RouteView } from './RouteView'
import type { Airport } from './types'
import { WeekendView } from './WeekendView'

type Tab = 'routes' | 'day' | 'weekend' | 'route'
const TABS: [Tab, string][] = [['routes', '🗺️ Dokąd stąd'], ['day', '📅 W wybrany dzień'], ['weekend', '🏖️ Weekend'], ['route', '🔎 Ceny trasy']]

export default function App() {
  const [origin, setOriginState] = useState<Airport | null>(null)
  const [cityAirports, setCityAirports] = useState<Airport[]>([])
  const [dest, setDest] = useState<Airport | null>(null)
  const [tab, setTab] = useState<Tab>('routes')
  const [error, setError] = useState('')

  const setOrigin = useCallback((a: Airport) => {
    setOriginState(a)
    localStorage.setItem('origin', a.iata)
    api.airport(a.iata).then(i => setCityAirports(i.cityAirports)).catch(() => setCityAirports([a]))
  }, [])

  const [ready, setReady] = useState(false)
  const [demo, setDemo] = useState(false)

  useEffect(() => {
    api.health().then(h => { setToday(h.today); setDemo(h.demo) }).catch(() => {}).finally(() => setReady(true))
    api.airport(localStorage.getItem('origin') ?? 'WAW')
      .catch(() => api.airport('WAW'))
      .then(i => { setOriginState(i.airport); setCityAirports(i.cityAirports) })
      .catch(e => setError(e.message))
  }, [])

  const showPrices = useCallback((to: Airport) => { setDest(to); setTab('route'); window.scrollTo({ top: 0 }) }, [])

  return (
    <div className="app">
      <header>
        <h1>✈️ Flight Radar</h1>
        <div className="origin">
          <AirportPicker label="Skąd lecę" value={origin} onChange={setOrigin} />
          {cityAirports.length > 1 && <small>Razem lotniska miasta: {cityAirports.map(a => `${a.name} (${a.iata})`).join(', ')}</small>}
        </div>
      </header>
      <nav className="tabs" role="tablist">
        {TABS.map(([id, label]) => (
          <button key={id} type="button" role="tab" aria-selected={tab === id} className={tab === id ? 'active' : ''} onClick={() => setTab(id)}>{label}</button>
        ))}
      </nav>
      {error && <p className="error">{error}</p>}
      {demo && <p className="note">Tryb pokazowy: zapisane ceny ze stycznia 2027 (najwięcej danych z Warszawy: 16.01, weekend 15–18.01, trasa do Barcelony).</p>}
      {origin && ready && (
        <main>
          {tab === 'routes' && <RoutesView origin={origin} onPrices={showPrices} />}
          {tab === 'day' && <DayView origin={origin} onPrices={showPrices} />}
          {tab === 'weekend' && <WeekendView origin={origin} onPrices={showPrices} />}
          {tab === 'route' && <RouteView origin={origin} dest={dest} setDest={setDest} setOrigin={setOrigin} />}
        </main>
      )}
      <footer>
        Ceny z wyszukiwarek Ryanair i Wizz Air, kupujesz zawsze na stronie linii. Ocena ceny – z historii zapisanej na tym komputerze.
        · <a href="https://github.com/PawelOsinskii/flight-radar-pl">kod na GitHubie</a>
      </footer>
    </div>
  )
}
