import { useMemo } from 'react'
import { api } from './api'
import { country, day, monthName, pln, time } from './format'
import { Flag } from './Flag'
import { useStored } from './Filters'
import { Arrow, Back, External } from './icons'
import { placeText } from './FareRow'
import type { FarFare, FarPlace, Origin } from './types'
import { usePolling } from './usePolling'
import { lang, t } from './i18n'

const changesText = (n: number) => n === 0 ? t('direct', 'bezpośredni')
  : n === 1 ? t('1 change', '1 przesiadka') : t(`${n} changes`, n < 5 ? `${n} przesiadki` : `${n} przesiadek`)
const hours = (min: number) => (min > 0 ? `${Math.floor(min / 60)} h ${String(min % 60).padStart(2, '0')} min` : '')

/**
 * "Cheapest to a country": pick e.g. Canada and see its cities with the cheapest tickets – changes allowed.
 * Prices are from recent Aviasales searches, so each ticket links to a live search.
 */
export function FarView({ origin, month }: { origin: Origin; month: string }) {
  const [code, setCode] = useStored<string>('far-country', '')
  const list = usePolling(`far:${origin.airport.iata}:${month}`, () => api.far(origin, month, ''))
  const picked = usePolling(code ? `far:${origin.airport.iata}:${month}:${code}` : null, () => api.far(origin, month, code))
  const countries = useMemo(() => [...(list.data?.countries ?? [])].sort((a, b) => country(a.code).localeCompare(country(b.code), lang)), [list.data])
  const cheapest = useMemo(() => [...countries].sort((a, b) => a.fromPln - b.fromPln), [countries])
  const known = countries.some(c => c.code === code)

  if (list.error) return <p className="error">{list.error}</p>
  if (!list.data) return <p className="loading">{t('Looking for the cheapest tickets from', 'Szukam najtańszych biletów z miasta')} {origin.airport.city}…</p>

  return (
    <section className="far" aria-label={t('Cheapest to a country', 'Najtaniej do kraju')}>
      {list.data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
      <div className="search-row">
        <label className="field"><span>{t('Country', 'Kraj')}</span>
          <select value={known ? code : ''} onChange={e => setCode(e.target.value)} aria-label={t('Country', 'Kraj')}>
            <option value="">{t('Choose a country…', 'Wybierz kraj…')}</option>
            {countries.map(c => <option key={c.code} value={c.code}>{country(c.code)} · {t('return from', 'tam i z powrotem od')} {pln(c.fromPln)}</option>)}
          </select>
        </label>
      </div>
      <p className="small muted">{t(`Flights with changes too, from ${origin.airport.city}${month ? ` in ${monthName(month)}` : ''}. Prices are what Aviasales users found in the last days – check the live price before booking.`,
        `Także loty z przesiadkami, z miasta ${origin.airport.city}${month ? ` w miesiącu: ${monthName(month)}` : ''}. Ceny to te, które w ostatnich dniach znaleźli użytkownicy Aviasales – przed rezerwacją sprawdź aktualną cenę.`)}</p>
      {!known && (
        <ul className="tiles" aria-label={t('Countries', 'Kraje')}>
          {cheapest.map(c => (
            <li key={c.code}><button type="button" className="tile country-tile" onClick={() => { setCode(c.code); window.scrollTo({ top: 0 }) }}>
              <Flag code={c.code} />
              <span className="tile-text"><b>{country(c.code)}</b><small>{t('there and back from', 'tam i z powrotem od')} <b className="great-text">{pln(c.fromPln)}</b></small></span>
              <Arrow size={18} />
            </button></li>
          ))}
        </ul>
      )}
      {known && <button type="button" className="btn back" onClick={() => setCode('')}><Back size={16} /> {t('All countries', 'Wszystkie kraje')}</button>}
      {known && picked.error && <p className="error">{picked.error}</p>}
      {known && !picked.data && !picked.error && <p className="loading">{t('Checking the cities of', 'Sprawdzam miasta:')} {country(code)}…</p>}
      {known && picked.data && (
        <ul className="far-places" aria-label={country(code)}>
          {picked.data.places.map(p => <Place key={p.airport.iata} p={p} />)}
        </ul>
      )}
    </section>
  )
}

function Place({ p }: { p: FarPlace }) {
  return (
    <li className="card far-place">
      <header>
        <h3><Flag code={p.airport.country} /> {p.airport.city} <small className="muted">({p.airport.iata}) · {p.km} km</small></h3>
        <a className="small" href={p.searchLink} target="_blank" rel="noreferrer">{t('Search all dates', 'Szukaj w innych terminach')} <External size={12} /></a>
      </header>
      {p.fares.length > 0 ? (
        <ul className="far-fares" aria-label={`${p.airport.city} – ${t('one way', 'w jedną stronę')}`}>
          {p.fares.map(f => <FareLine key={f.link + f.departure} f={f} />)}
        </ul>
      ) : <p className="small muted">{t('No recent one-way price.', 'Brak świeżej ceny w jedną stronę.')}</p>}
      <p className="small muted">{t('Return ticket seen from', 'Bilet tam i z powrotem widziany od')} <b>{pln(p.returnPln)}</b>
        {' '}({changesText(p.returnChanges)}, {day(p.returnOut)}{p.returnBack ? ` – ${day(p.returnBack)}` : ''})</p>
    </li>
  )
}

function FareLine({ f }: { f: FarFare }) {
  return (
    <li className="far-fare">
      <span className="far-price"><b>{pln(f.pln)}</b> <small className="muted">{t('one way', 'w jedną stronę')}</small></span>
      <span className="far-when">{day(f.departure)} {time(f.departure)} · {placeText(f.from)} → {placeText(f.to)}</span>
      <span className="far-how small"><i className="dot" style={{ background: f.color }} /> {f.airlineName} · {changesText(f.changes)}{f.minutes ? ` · ${hours(f.minutes)}` : ''}</span>
      <a className="btn small" href={f.link} target="_blank" rel="noreferrer">{f.link.includes('aviasales') ? t('See on Aviasales', 'Zobacz na Aviasales') : t('Check the price', 'Sprawdź cenę')} <External size={12} /></a>
    </li>
  )
}
