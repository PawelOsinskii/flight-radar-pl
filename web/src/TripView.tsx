import { useEffect, useMemo, useState } from 'react'
import { api } from './api'
import { addDays, ago, day, isoDate, pln, today } from './format'
import { CompareLinks, FlightsOnly, OtherHome, returnLabel, siteOf } from './FareRow'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Calendar, Clock, External, Hourglass, Landing, Tag, TakeOff } from './icons'
import type { MapPoint } from './MapView'
import { MapView } from './LazyMap'
import { LegRow, Pass, PassRoute } from './Pass'
import type { Airport, Fare, Origin, Trip, TripWindow } from './types'
import { usePolling } from './usePolling'
import { WatchStar } from './Watched'
import { ShareButton, shareUrl } from './share'
import { lang, pl, t } from './i18n'

type Sort = 'cheap' | 'az' | 'long'
const same = (a: TripWindow | null, b: TripWindow) => !!a && a.outFrom === b.outFrom && a.outTo === b.outTo && a.backFrom === b.backFrom && a.backTo === b.backTo

/** "Trip": out between two dates, back between two dates – weekends are suggestions, any dates can be typed in. */
export function TripView({ origin, onPrices, initial }: {
  origin: Origin; onPrices: (to: Airport) => void; initial?: { w: TripWindow; minHours: number; max: string; place?: Place }
}) {
  const [presets, setPresets] = useState<TripWindow[]>([])
  const [w, setW] = useState<TripWindow | null>(initial?.w ?? null)
  const [minHours, setMinHours] = useState(initial?.minHours ?? 24)
  const [maxPrice, setMaxPrice] = useState(initial?.max ?? '')
  const [place, setPlace] = useState<Place>(initial?.place ?? anyPlace)
  const [sort, setSort] = useStored<Sort>('trip-sort', 'cheap')
  const [view, setView] = useStored<'list' | 'map'>('trip-view', 'list')

  useEffect(() => {
    api.weekends().then(p => { setPresets(p); setW(x => x ?? p[0] ?? null) }).catch(() => setPresets([]))
  }, [])

  const set = (k: keyof TripWindow, v: string) => setW(x => {
    if (!x || !v) return x
    const n = { ...x, [k]: v }
    // keep the ranges in order while typing: the end follows the start, the return never before the outbound
    if (k === 'outFrom' && n.outTo < v) n.outTo = v
    if (k === 'backFrom' && n.backTo < v) n.backTo = v
    if (k === 'outFrom' && n.backFrom < v) { n.backFrom = addDays(v, 2); if (n.backTo < n.backFrom) n.backTo = n.backFrom }
    return n
  })

  const key = w ? `${origin.airport.iata}:${origin.only}:${w.outFrom}:${w.outTo}:${w.backFrom}:${w.backTo}:${minHours}` : null
  const { data, error, loading } = usePolling(key, () => api.trip(origin, w!, minHours))

  const priced = useMemo(() => (data?.trips ?? []).filter(t => !maxPrice || t.totalPln <= Number(maxPrice)), [data, maxPrice])
  const trips = useMemo(() => {
    const city = (t: Trip) => t.out.to.city || t.out.to.name
    return priced.filter(t => matches(place, t.out.to.country)).sort(
      sort === 'az' ? (a, b) => city(a).localeCompare(city(b), lang) : sort === 'long' ? (a, b) => b.hoursThere - a.hoursThere : (a, b) => a.totalPln - b.totalPln)
  }, [priced, place, sort])

  const points: MapPoint[] = useMemo(() => trips.map(x => ({
    airport: x.out.to, color: x.out.airline === x.back.airline ? x.out.color : '#7c3aed', label: pln(x.totalPln),
    title: `${x.out.to.city}: ${pln(x.totalPln)} ${t('return', 'tam i z powrotem')}`, onClick: () => onPrices(x.out.to),
  })), [trips, onPrices])

  const min = isoDate(today())
  return (
    <>
      <div className="chips weekends" role="group" aria-label={t('Suggested weekends', 'Proponowane weekendy')}>
        {presets.map(p => (
          <button key={p.outFrom} type="button" className="chip" aria-pressed={same(w, p)} onClick={() => setW(p)}>
            {day(p.outFrom)} – {day(p.backTo)}
          </button>
        ))}
      </div>
      {w && (
        <div className="search-row">
          <fieldset className="range">
            <legend><TakeOff size={16} /> {t('Outbound between', 'Wylot między')}</legend>
            <input type="date" value={w.outFrom} min={min} onChange={e => set('outFrom', e.target.value)} aria-label={t('Outbound from', 'Wylot od')} />
            <span>{t('and', 'a')}</span>
            <input type="date" value={w.outTo} min={w.outFrom} onChange={e => set('outTo', e.target.value)} aria-label={t('Outbound to', 'Wylot do')} />
          </fieldset>
          <fieldset className="range">
            <legend><Landing size={16} /> {t('Return between', 'Powrót między')}</legend>
            <input type="date" value={w.backFrom} min={w.outFrom} onChange={e => set('backFrom', e.target.value)} aria-label={t('Return from', 'Powrót od')} />
            <span>{t('and', 'a')}</span>
            <input type="date" value={w.backTo} min={w.backFrom} onChange={e => set('backTo', e.target.value)} aria-label={t('Return to', 'Powrót do')} />
          </fieldset>
          <label className="field"><span><Clock size={16} /> {t('Time there at least', 'Na miejscu co najmniej')}</span>
            <select value={minHours} onChange={e => setMinHours(Number(e.target.value))} aria-label={t('Time there at least', 'Na miejscu co najmniej')}>
              <option value={6}>{t('6 hours', '6 godzin')}</option><option value={24}>{t('1 day', '1 dzień')}</option><option value={36}>{t('1.5 days', '1,5 dnia')}</option>
              <option value={48}>{t('2 days', '2 dni')}</option><option value={72}>{t('3 days', '3 dni')}</option><option value={120}>{t('5 days', '5 dni')}</option>
            </select>
          </label>
          <label className="field"><span><Tag size={16} /> {t('Total max (PLN)', 'Razem maks. (zł)')}</span>
            <input type="number" min={0} step={50} value={maxPrice} placeholder={t('no limit', 'bez limitu')} onChange={e => setMaxPrice(e.target.value)} aria-label={t('Total max (PLN)', 'Razem maks. (zł)')} />
          </label>
          <ShareButton title={t('Trips', 'Wyjazdy')} url={() => shareUrl(origin, { tab: 'trip', w, minHours, max: maxPrice, place })} />
        </div>
      )}
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">{t('Looking for trips…', 'Szukam wyjazdów…')}</p>}
      {data && (
        <>
          <PlaceFilter value={place} onChange={setPlace} countryCodes={priced.map(t => t.out.to.country)} />
          <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
            sorts={[['cheap', t('Cheapest first', 'Najtańsze najpierw')], ['az', t('City A–Z', 'Miasto A–Z')], ['long', t('Longest stay', 'Najdłuższy pobyt')]]}>
            <p className="summary"><b>{trips.length}</b> {t(trips.length === 1 ? 'city' : 'cities', 'miast')}: {t('out', 'wylot')} {day(data.window.outFrom)}–{day(data.window.outTo)},{' '}
              {t('back', 'powrót')} {day(data.window.backFrom)}–{day(data.window.backTo)} {t('from', 'z')} {data.airports.map(a => a.iata).join(' + ')}</p>
          </Toolbar>
          {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> {t(`Fetching Wizz Air prices – ${data.pending} routes left. More trips may still appear.`, `Pobieram ceny Wizz Air – zostało tras: ${data.pending}. Mogą się jeszcze pojawić kolejne wyjazdy.`)}</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {view === 'map' && <MapView origins={data.airports} points={points} />}
          {view === 'list' && (
            <ul className="cards" aria-label={t('Trips', 'Wyjazdy')}>
              {trips.map(t => <TripCard key={t.out.to.iata} t={t} onPrices={onPrices} />)}
            </ul>
          )}
          {trips.length === 0 && data.pending === 0 && <EmptyTrips total={data.trips.length} priced={priced.length} minHours={minHours} />}
        </>
      )}
    </>
  )
}

function TripCard({ t: trip, onPrices }: { t: Trip; onPrices: (to: Airport) => void }) {
  const short = (f: Fare) => siteOf(f)
  return (
    <Pass tone="trip" label={trip.out.to.city || trip.out.to.name}
      main={<>
        <div className="pass-head"><span>{t('Return trip', 'Tam i z powrotem')}</span><span className="muted">{t(`about ${Math.round(trip.hoursThere)} h there`, `około ${Math.round(trip.hoursThere)} h na miejscu`)}</span></div>
        <PassRoute from={trip.out.from} to={trip.out.to} />
        <div className="pass-legs">
          <LegRow k={t('Out', 'Tam')} f={trip.out} price={trip.pricedTogether ? undefined : pln(trip.out.pln)} />
          <LegRow k={t('Back', 'Powrót')} f={trip.back} price={trip.pricedTogether ? undefined : pln(trip.back.pln)} />
        </div>
        <OtherHome left={trip.out.from} home={trip.back.to} />
        {trip.pricedTogether && <p className="small muted" title={t('The price of a return ticket from a recent Aviasales search – check it on the airline\'s site or Google Flights.', 'Cena biletu w obie strony z niedawnego wyszukiwania na Aviasales – sprawdź ją na stronie linii albo w Google Flights.')}>
          {t(`Return ticket seen on Aviasales ${ago(trip.out.fetchedAtUtc)} – the price may have changed.`, `Bilet w obie strony widziany na Aviasales ${ago(trip.out.fetchedAtUtc)} – cena mogła się zmienić.`)}</p>}
        {/* Google Flights is the main button already */}
        <CompareLinks links={trip.compare?.filter(l => !trip.returnLink.startsWith('https://www.google.com') || l.name !== 'Google Flights') ?? null} />
      </>}
      stub={<>
        <small className="stub-k">{t('Total return fare', 'Łącznie w obie strony')}</small>
        <b className="price-big">{pln(trip.totalPln)}</b><FlightsOnly />
        {trip.returnLink
          ? <a className="btn primary" href={trip.returnLink} target="_blank" rel="noreferrer">{trip.pricedTogether && !/ryanair|wizzair/.test(trip.returnLink) ? t('Check return on Google Flights', 'Sprawdź powrót w Google Flights') : returnLabel(trip.out)} <External size={15} /></a>
          : <>
              <a className="btn primary" href={trip.out.link} target="_blank" rel="noreferrer">{t('Out', 'Tam')}: {short(trip.out)} <External size={15} /></a>
              <a className="btn primary" href={trip.back.link} target="_blank" rel="noreferrer">{t('Back', 'Powrót')}: {short(trip.back)} <External size={15} /></a>
            </>}
        <WatchStar fares={[trip.out, trip.back]} title={`${trip.out.from.city || trip.out.from.iata} ⇄ ${trip.out.to.city || trip.out.to.iata}`} />
        <button type="button" className="btn" onClick={() => onPrices(trip.out.to)}><Calendar size={15} /> {t('Price calendar', 'Kalendarz cen')}</button>
      </>} />
  )
}

/** Why the list is empty – and what to change. */
function EmptyTrips({ total, priced, minHours }: { total: number; priced: number; minHours: number }) {
  if (total > 0 && priced === 0) return <p className="note">{t(`All ${total} trips cost more than your total max – raise the limit or clear it.`, `Wszystkie wyjazdy (${total}) kosztują więcej niż Twój limit – podnieś go albo wyczyść.`)}</p>
  if (total > 0) return <p className="note">{t(`${total} trips found, but none in the picked continents or countries – clear the filters above.`, `Znaleziono wyjazdy (${total}), ale żaden w wybranych kontynentach lub krajach – wyczyść filtry powyżej.`)}</p>
  return (
    <div className="note">
      <b>{t('No return flights for these days.', 'Brak lotów tam i z powrotem w te dni.')}</b> {t('Nobody flies there and back from here directly in this window', 'Nikt nie lata stąd bezpośrednio tam i z powrotem w tym terminie')}{minHours > 6 ? (pl ? ` przy co najmniej ${minHours >= 24 ? `${minHours / 24} dn.` : `${minHours} h`} na miejscu` : ` with at least ${minHours >= 24 ? `${minHours / 24} day${minHours > 24 ? 's' : ''}` : `${minHours} hours`} there`) : ''}. {t('Try:', 'Spróbuj:')}
      <ul>
        {minHours > 6 && <li>{t('a shorter time there,', 'krótszego pobytu,')}</li>}
        <li>{t('one more day for the outbound or the return,', 'jednego dnia więcej na wylot lub powrót,')}</li>
        <li>{t('another weekend from the suggestions, or the whole city instead of one airport.', 'innego weekendu z propozycji albo całego miasta zamiast jednego lotniska.')}</li>
      </ul>
    </div>
  )
}
