import { useCallback, useEffect, useState } from 'react'
import { AirportPicker, originText } from './AirportPicker'
import { api } from './api'
import { setToday } from './format'
import { DayView } from './DayView'
import { Ball, Calendar, Chart, Globe, Plane, Suitcase } from './icons'
import { MatchView } from './MatchView'
import { RoutesView } from './RoutesView'
import { RouteView } from './RouteView'
import { TripView } from './TripView'
import type { Airport, Origin } from './types'

type Tab = 'routes' | 'day' | 'trip' | 'route' | 'match'
const TABS: { id: Tab; icon: React.ReactNode; title: string; text: string }[] = [
  { id: 'routes', icon: <Globe size={26} />, title: 'Explore', text: 'Where can I fly direct?' },
  { id: 'day', icon: <Calendar size={26} />, title: 'One day', text: 'Every flight on a date' },
  { id: 'trip', icon: <Suitcase size={26} />, title: 'Trip', text: 'There and back, any dates' },
  { id: 'route', icon: <Chart size={26} />, title: 'Route prices', text: 'A month of prices' },
  { id: 'match', icon: <Ball size={26} />, title: 'Fly to a match', text: 'Land before kickoff' },
]

const saved = (): { code: string; only: boolean } => {
  try { return JSON.parse(localStorage.getItem('origin2') ?? '') } catch { return { code: localStorage.getItem('origin') ?? 'WAW', only: false } }
}

export default function App() {
  const [origin, setOriginState] = useState<Origin | null>(null)
  const [cityAirports, setCityAirports] = useState<Airport[]>([])
  const [dest, setDest] = useState<Airport | null>(null)
  const [tab, setTab] = useState<Tab>('routes')
  const [error, setError] = useState('')
  const [ready, setReady] = useState(false)
  const [demo, setDemo] = useState(false)

  const load = useCallback((code: string, only: boolean) =>
    api.airport(code).then(i => { setOriginState({ airport: i.airport, only }); setCityAirports(i.cityAirports) }), [])

  const setOrigin = useCallback((o: Origin) => {
    setOriginState(o)
    localStorage.setItem('origin2', JSON.stringify({ code: o.airport.iata, only: o.only }))
    api.airport(o.airport.iata).then(i => setCityAirports(i.cityAirports)).catch(() => setCityAirports([o.airport]))
  }, [])

  useEffect(() => {
    api.health().then(h => { setToday(h.today); setDemo(h.demo) }).catch(() => {}).finally(() => setReady(true))
    const s = saved()
    load(s.code, s.only).catch(() => load('WAW', false)).catch(e => setError(e.message))
  }, [load])

  const showPrices = useCallback((to: Airport) => { setDest(to); setTab('route'); window.scrollTo({ top: 0, behavior: 'smooth' }) }, [])
  const airports = origin?.only ? [origin.airport] : cityAirports

  return (
    <div className="page">
      <header className="hero">
        <div className="hero-inner">
          <div className="brand">
            <span className="logo"><Plane size={28} /></span>
            <div>
              <h1>Flight Radar</h1>
              <p>Cheap direct flights – and whether the price is really a deal</p>
            </div>
          </div>
          <div className="origin">
            <AirportPicker label="Flying from" value={origin} text={originText(origin, cityAirports)} onChange={setOrigin} />
            {airports.length > 1 && <small>Together: {airports.map(a => `${a.name} (${a.iata})`).join(' + ')}</small>}
          </div>
          <nav className="modes" role="tablist" aria-label="What to search">
            {TABS.map(t => (
              <button key={t.id} type="button" role="tab" aria-selected={tab === t.id} className="mode" onClick={() => setTab(t.id)}>
                {t.icon}
                <span><b>{t.title}</b><small>{t.text}</small></span>
              </button>
            ))}
          </nav>
        </div>
      </header>
      <main className="content">
        {error && <p className="error">{error}</p>}
        {demo && <p className="note">Demo mode: saved prices for January 2027 (most data from Warsaw: 16 Jan, the weekend of 15–18 Jan, the Barcelona and Lisbon routes; Fly to a match: Inter – Juventus on 10 Jan).</p>}
        {origin && ready && (
          <>
            {tab === 'routes' && <RoutesView origin={origin} onPrices={showPrices} />}
            {tab === 'day' && <DayView origin={origin} onPrices={showPrices} />}
            {tab === 'trip' && <TripView origin={origin} onPrices={showPrices} />}
            {tab === 'match' && <MatchView origin={origin} />}
            {tab === 'route' && <RouteView origin={origin} dest={dest} setDest={setDest} setOrigin={setOrigin} />}
          </>
        )}
      </main>
      <footer>
        Live prices from Ryanair and Wizz Air, other airlines from recent Aviasales searches (Travelpayouts) – you always book on the airline's site.
        Price ratings come from the history saved on this computer. · <a href="https://github.com/PawelOsinskii/flight-radar-pl">Source on GitHub</a>
      </footer>
    </div>
  )
}
