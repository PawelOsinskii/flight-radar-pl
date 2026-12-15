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
const TABS: [Tab, string][] = [['routes', '🗺️ Where from here'], ['day', '📅 On a chosen day'], ['weekend', '🏖️ Weekend'], ['route', '🔎 Route prices']]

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
          <AirportPicker label="Flying from" value={origin} onChange={setOrigin} />
          {cityAirports.length > 1 && <small>All city airports together: {cityAirports.map(a => `${a.name} (${a.iata})`).join(', ')}</small>}
        </div>
      </header>
      <nav className="tabs" role="tablist">
        {TABS.map(([id, label]) => (
          <button key={id} type="button" role="tab" aria-selected={tab === id} className={tab === id ? 'active' : ''} onClick={() => setTab(id)}>{label}</button>
        ))}
      </nav>
      {error && <p className="error">{error}</p>}
      {demo && <p className="note">Demo mode: saved prices for January 2027 (most data from Warsaw: 16 Jan, the weekend of 15–18 Jan, the Barcelona route).</p>}
      {origin && ready && (
        <main>
          {tab === 'routes' && <RoutesView origin={origin} onPrices={showPrices} />}
          {tab === 'day' && <DayView origin={origin} onPrices={showPrices} />}
          {tab === 'weekend' && <WeekendView origin={origin} onPrices={showPrices} />}
          {tab === 'route' && <RouteView origin={origin} dest={dest} setDest={setDest} setOrigin={setOrigin} />}
        </main>
      )}
      <footer>
        Prices live from Ryanair and Wizz Air, other airlines from recent Aviasales searches (Travelpayouts); you always book on the airline's site. Price ratings come from the history saved on this computer.
        · <a href="https://github.com/PawelOsinskii/flight-radar-pl">source on GitHub</a>
      </footer>
    </div>
  )
}
