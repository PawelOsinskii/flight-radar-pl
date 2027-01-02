import { useMemo, useState } from 'react'
import { api } from './api'
import { country, day, monthName, months, pln } from './format'
import { Flag } from './Flag'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Arrow, Calendar, Hourglass } from './icons'
import type { MapPoint } from './MapView'
import { MapView } from './LazyMap'
import type { Airport, Destination, Origin } from './types'
import { usePolling } from './usePolling'
import { plain } from './TeamSearch'
import { ShareButton, shareUrl } from './share'
import { lang, t, plural } from './i18n'
import { FarView } from './FarView'

const MIXED = '#7c3aed'
type Sort = 'az' | 'near' | 'country'

/** "Explore": every direct destination from the city (or one airport) – tiles A–Z or a map, filtered by continents and countries. */
export function RoutesView({ origin, onPrices, initial }: { origin: Origin; onPrices: (to: Airport) => void; initial?: { month: string; place?: Place } }) {
  const [place, setPlace] = useState<Place>(initial?.place ?? anyPlace)
  const [airline, setAirline] = useState('')
  const [typed, setTyped] = useState('')
  const [month, setMonth] = useState(initial?.month ?? '')   // '' – any time
  const [sort, setSort] = useStored<Sort>('explore-sort', 'az')
  const [view, setView] = useStored<'list' | 'map'>('explore-view', 'list')
  const [mode, setMode] = useStored<'direct' | 'far'>('explore-mode', 'far')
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
    const q = plain(typed.trim())
    const list = byAirline.filter(d => matches(place, d.airport.country) && (!q || plain(`${d.airport.city} ${d.airport.name} ${d.airport.iata} ${country(d.airport.country)}`).includes(q)))
    const city = (d: Destination) => d.airport.city || d.airport.name
    return list.sort(sort === 'near' ? (a, b) => a.km - b.km
      : sort === 'country' ? (a, b) => country(a.airport.country).localeCompare(country(b.airport.country), lang) || city(a).localeCompare(city(b), lang)
      : (a, b) => city(a).localeCompare(city(b), lang) || a.airport.name.localeCompare(b.airport.name, lang))
  }, [byAirline, place, sort, typed])

  const points: MapPoint[] = useMemo(() => shown.map(d => {
    const names = [...new Set(d.airlines.map(a => a.name))]
    return {
      airport: d.airport, color: names.length > 1 ? MIXED : d.airlines[0].color,
      title: `${d.airport.city} (${d.airport.iata}) · ${d.km} km<br>${d.airlines.map(a => `${a.name} ${t('from', 'z')} ${a.from}`).join('<br>')}`,
      onClick: () => onPrices(d.airport),
    }
  }), [shown, onPrices])

  const monthPicker = (
    <div className="search-row">
      <label className="field"><span><Calendar size={16} /> {t('When', 'Kiedy')}</span>
        <select value={month} onChange={e => setMonth(e.target.value)} aria-label={t('When', 'Kiedy')}>
          <option value="">{t('Any time', 'Kiedykolwiek')}</option>
          {months().map(m => <option key={m} value={m}>{monthName(m)}</option>)}
        </select>
      </label>
      <ShareButton title={`${t('Flights from', 'Loty z miasta')} ${origin.airport.city}`} url={() => shareUrl(origin, { tab: 'routes', month, place: mode === 'direct' ? place : undefined })} />
      {month && mode === 'direct' && <p className="small muted">{t(`Only places with a direct flight in ${monthName(month)}, with the cheapest Ryanair / Wizz Air one-way price.`, `Tylko miejsca z lotem bezpośrednim w miesiącu: ${monthName(month)}, z najtańszą ceną w jedną stronę Ryanair / Wizz Air.`)}</p>}
    </div>
  )
  const modeSwitch = (
    <div className="segmented explore-mode" role="group" aria-label={t('What to look for', 'Czego szukasz')}>
      <button type="button" aria-pressed={mode === 'far'} onClick={() => setMode('far')}>{t('Cheapest to a country', 'Najtaniej do kraju')}</button>
      <button type="button" aria-pressed={mode === 'direct'} onClick={() => setMode('direct')}>{t('Direct flights', 'Loty bezpośrednie')}</button>
    </div>
  )
  if (mode === 'far') return <>{modeSwitch}{monthPicker}<FarView origin={origin} month={month} /></>
  if (error) return <>{modeSwitch}{monthPicker}<p className="error">{error}</p></>
  if (!data) return <>{modeSwitch}{monthPicker}<p className="loading">{t('Looking for routes from', 'Szukam tras z miasta')} {origin.airport.city}…</p></>

  return (
    <>
      {modeSwitch}
      {monthPicker}
      <label className="field team-search"><span>{t('Find a place', 'Znajdź kierunek')}</span>
        <input type="search" value={typed} placeholder={t('City or country', 'Miasto albo kraj')} onChange={e => setTyped(e.target.value)} />
      </label>
      <PlaceFilter value={place} onChange={setPlace} countryCodes={byAirline.map(d => d.airport.country)} />
      <div className="chips airlines" role="group" aria-label={t('Airline', 'Linia')}>
        <button type="button" className="chip" aria-pressed={!airline} onClick={() => setAirline('')}>{t('All airlines', 'Wszystkie linie')}</button>
        {airlines.map(([n, { n: count, color }]) => (
          <button key={n} type="button" className="chip" aria-pressed={airline === n} onClick={() => setAirline(airline === n ? '' : n)}>
            <i className="dot" style={{ background: color }} /> {n} <small>{count}</small>
          </button>
        ))}
      </div>
      <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
        sorts={[['az', t('City A–Z', 'Miasto A–Z')], ['near', t('Nearest first', 'Najbliższe najpierw')], ['country', t('By country', 'Wg kraju')]]}>
        <p className="summary"><b>{shown.length}</b> {t(shown.length === 1 ? 'destination' : 'destinations', plural(shown.length, 'kierunek bezpośredni', 'kierunki bezpośrednie', 'kierunków bezpośrednich'))} {t('direct from', 'z')} {data.airports.map(a => a.iata).join(' + ')}
          {data.month && <> {t('in', 'w miesiącu:')} {monthName(data.month)}{none > 0 && <span className="muted"> · {t(`${none} more without flights that month`, `jeszcze ${none} bez lotów w tym miesiącu`)}</span>}</>}</p>
      </Toolbar>
      {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> {t(`Checking Wizz Air timetables for ${monthName(data.month!)} – ${data.pending} left.`, `Sprawdzam rozkłady Wizz Air na ${monthName(data.month!)} – zostało ${data.pending}.`)}</p>}
      {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
      {view === 'map' && (
        <>
          <MapView origins={data.airports} points={points} />
          <p className="legend small"><span><i style={{ background: MIXED }} /> {t('several airlines', 'kilka linii')}</span> {t('Click a pin to see prices.', 'Kliknij pinezkę, żeby zobaczyć ceny.')}</p>
        </>
      )}
      {view === 'list' && (
        <ul className="tiles" aria-label={t('Destinations', 'Kierunki')}>
          {shown.map(d => <Tile key={d.airport.iata} d={d} onPrices={onPrices} twin={shown.some(x => x !== d && x.airport.city === d.airport.city)} />)}
        </ul>
      )}
      {shown.length === 0 && <p className="muted">{t('No destinations match the filters.', 'Żaden kierunek nie pasuje do filtrów.')}</p>}
      {data.month && unsure.length > 0 && (
        <details className="unsure">
          <summary>{t(`${unsure.length} more ${unsure.length === 1 ? 'place' : 'places'} of other airlines – not confirmed for ${monthName(data.month)}`, `Jeszcze ${unsure.length} ${plural(unsure.length, 'miejsce', 'miejsca', 'miejsc')} innych linii – niepotwierdzone na ${monthName(data.month)}`)}</summary>
          <p className="small muted">{t('Ryanair and Wizz Air show all their flights; other airlines only what people searched on Aviasales recently, so these may still fly that month.', 'Ryanair i Wizz Air pokazują wszystkie swoje loty; inne linie tylko to, czego ludzie szukali ostatnio na Aviasales, więc te mogą jednak latać w tym miesiącu.')}</p>
          <ul className="tiles" aria-label={t('Not confirmed', 'Niepotwierdzone')}>
            {unsure.filter(d => matches(place, d.airport.country)).map(d => <Tile key={d.airport.iata} d={d} onPrices={onPrices} />)}
          </ul>
        </details>
      )}
      <p className="small muted">{t('Ryanair and Wizz Air routes come from their sites, other airlines from recent Aviasales searches (Travelpayouts).', 'Trasy Ryanair i Wizz Air pochodzą z ich stron, innych linii – z ostatnich wyszukiwań na Aviasales (Travelpayouts).')}</p>
    </>
  )
}

/** twin – another airport of the same city is on the list, so the airport is named ("London · Stansted"). */
function Tile({ d, onPrices, twin }: { d: Destination; onPrices: (to: Airport) => void; twin?: boolean }) {
  const names = [...new Map(d.airlines.map(a => [a.name, a])).values()]
  const since = d.airlines.find(a => a.since)?.since
  return (
    <li>
      <button type="button" className="tile" onClick={() => onPrices(d.airport)} aria-label={`${d.airport.city} – ${t('prices', 'ceny')}`}>
        <span className="tile-code" aria-hidden="true">{d.airport.iata}</span>
        <span className="tile-text">
          <b>{twin && d.airport.name && d.airport.name !== d.airport.city ? d.airport.name : d.airport.city || d.airport.name}</b>
          <small className="inline"><Flag code={d.airport.country} /> {country(d.airport.country)} · {d.km.toLocaleString(lang)} km</small>
          <span className="tile-airlines">
            {names.map(a => <span key={a.name} className="airline"><i style={{ background: a.color }} />{a.name}</span>)}
          </span>
          {since && <span className="new">{t('New route from', 'Nowa trasa od')} {day(since)}</span>}
          {d.fromPln != null && <span className="from-price">{t('from', 'od')} <b>{pln(d.fromPln)}</b> {t('one way', 'w jedną stronę')}</span>}
        </span>
        <Arrow size={18} />
      </button>
    </li>
  )
}
