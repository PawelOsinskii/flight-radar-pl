import { useMemo, useState } from 'react'
import { api } from './api'
import { dealPercent, isoDate, longDay, nextSaturday, pln, today } from './format'
import { DealCard } from './FareRow'
import { anyPlace, matches, PlaceFilter, Toolbar, useStored, type Place } from './Filters'
import { Calendar, Hourglass, Tag } from './icons'
import type { MapPoint } from './MapView'
import { MapView } from './LazyMap'
import type { Airport, Fare, Origin } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'
import { lang, plural, t } from './i18n'

type Sort = 'cheap' | 'deal' | 'az' | 'time'
const city = (f: Fare) => f.to.city || f.to.name

/** "One day": every departure that day, as deal cards – cheapest or biggest deal first. */
export function DayView({ origin, onPrices, initial }: { origin: Origin; onPrices: (to: Airport) => void; initial?: { date: string; max: string; place?: Place } }) {
  const [date, setDate] = useState(initial?.date ?? nextSaturday())
  const [maxPrice, setMaxPrice] = useState(initial?.max ?? '')
  const [place, setPlace] = useState<Place>(initial?.place ?? anyPlace)
  const [sort, setSort] = useStored<Sort>('day-sort', 'cheap')
  const [view, setView] = useStored<'list' | 'map'>('day-view', 'list')
  const { data, error, loading } = usePolling(date ? `${origin.airport.iata}:${origin.only}:${date}` : null, () => api.day(origin, date))

  const priced = useMemo(() => (data?.fares ?? []).filter(f => !maxPrice || (f.pln ?? Infinity) <= Number(maxPrice)), [data, maxPrice])
  const shown = useMemo(() => {
    const list = priced.filter(f => matches(place, f.to.country))
    const deal = (f: Fare) => dealPercent(f.pln, f.rating.median) ?? -999
    return list.sort(sort === 'deal' ? (a, b) => deal(b) - deal(a)
      : sort === 'az' ? (a, b) => city(a).localeCompare(city(b), lang)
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
        <label className="field"><span><Calendar size={16} /> {t('Departure date', 'Data wylotu')}</span>
          <input type="date" value={date} min={isoDate(today())} onChange={e => setDate(e.target.value)} aria-label={t('Departure date', 'Data wylotu')} />
        </label>
        <label className="field"><span><Tag size={16} /> {t('Max price (PLN)', 'Cena maks. (zł)')}</span>
          <input type="number" min={0} step={50} value={maxPrice} placeholder={t('no limit', 'bez limitu')} onChange={e => setMaxPrice(e.target.value)} aria-label={t('Max price (PLN)', 'Cena maks. (zł)')} />
        </label>
        <ShareButton title={`${t('Flights on', 'Loty:')} ${longDay(date)}`} url={() => (date ? shareUrl(origin, { tab: 'day', date, max: maxPrice, place }) : null)} />
      </div>
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">{t('Looking for flights on', 'Szukam lotów:')} {longDay(date)}…</p>}
      {data && (
        <>
          <PlaceFilter value={place} onChange={setPlace} countryCodes={priced.map(f => f.to.country)} />
          <Toolbar sort={sort} onSort={setSort} view={view} onView={setView}
            sorts={[['cheap', t('Cheapest first', 'Najtańsze najpierw')], ['deal', t('Best deal first', 'Największa okazja najpierw')], ['az', t('City A–Z', 'Miasto A–Z')], ['time', t('Departure time', 'Godzina wylotu')]]}>
            <p className="summary"><b>{shown.length}</b> {t(`${shown.length === 1 ? 'flight' : 'flights'} on ${longDay(data.date)} from`, `${plural(shown.length, 'lot', 'loty', 'lotów')}, ${longDay(data.date)}, z`)} {data.airports.map(a => a.iata).join(' + ')}</p>
          </Toolbar>
          {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> {t(`Fetching live Wizz Air prices and price calendars for the ratings – ${data.pending} left. Until then Wizz Air shows prices seen on Aviasales.`, `Pobieram aktualne ceny Wizz Air i kalendarze cen do ocen – zostało ${data.pending}. Do tego czasu Wizz Air pokazuje ceny widziane na Aviasales.`)}</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {view === 'map' && <MapView origins={data.airports} points={points} />}
          {view === 'list' && (
            <ul className="cards" aria-label={t('Flights', 'Loty')}>
              {shown.map(f => <DealCard key={`${f.airline}${f.from.iata}${f.to.iata}${f.departure}`} f={f} onPrices={() => onPrices(f.to)} />)}
            </ul>
          )}
          {shown.length === 0 && data.pending === 0 && <p className="muted">{t('No flights match the filters.', 'Żaden lot nie pasuje do filtrów.')}</p>}
        </>
      )}
    </>
  )
}
