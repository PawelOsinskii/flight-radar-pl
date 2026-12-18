import { ago, dealPercent, pln, time, verdictLabel } from './format'
import { FlightFields, Pass, PassRoute } from './Pass'
import { Arrow, Calendar, External } from './icons'
import type { Airport, Fare, LinkItem } from './types'
import { WatchStar } from './Watched'
import { t } from './i18n'

const isWizz = (a: string) => ['W6', 'W4', 'W9'].includes(a)
const isRyanair = (a: string) => ['FR', 'RK', 'AL', 'OE'].includes(a)
/** Where the button leads: the airline's own site for Ryanair and Wizz Air, Google Flights for the others. */
export const siteOf = (f: Fare) => (isWizz(f.airline) ? 'wizzair.com' : isRyanair(f.airline) ? 'ryanair.com' : 'Google Flights')
export const linkLabel = (f: Fare) => (siteOf(f) === 'Google Flights' ? t('Check on Google Flights', 'Sprawdź w Google Flights') : t(`Book on ${siteOf(f)}`, `Rezerwuj na ${siteOf(f)}`))
export const returnLabel = (f: Fare) => t(`Book return on ${siteOf(f)}`, `Rezerwuj tam i z powrotem na ${siteOf(f)}`)

/** "Rzeszów (RZE)" – the city people know, with the airport code the airline shows. */
// a non-breaking space keeps the code with its city on a narrow phone screen
export const placeText = (a: Airport) => (a.city && a.city !== a.iata ? `${a.city}\u00a0(${a.iata})` : a.name ? `${a.name}\u00a0(${a.iata})` : a.iata)

export function Times({ f }: { f: Fare }) {
  if (f.times && f.times.length > 0)
    return <span>{placeText(f.from)} → {placeText(f.to)} · {f.times.length === 1 ? `${t('departs', 'wylot')} ${f.times[0]}` : `${t('departures', 'wyloty')} ${f.times.join(', ')}`}</span>
  return <span>{placeText(f.from)}{'\u00a0'}{time(f.departure)} → {placeText(f.to)}{'\u00a0'}{time(f.arrival)}{f.flightNumber ? ` · ${f.flightNumber}` : ''}</span>
}

export function Airline({ f }: { f: Fare }) {
  return <span className="airline"><i style={{ background: f.color }} />{f.airlineName}</span>
}

export function Source({ f }: { f: Fare }) {
  return f.source === 'Travelpayouts'
    ? <span className="muted" title={t('The cheapest price seen in Aviasales searches – it may have changed since.', 'Najtańsza cena widziana w wyszukiwaniach na Aviasales – mogła się od tego czasu zmienić.')}>{t('seen on Aviasales', 'widziana na Aviasales')} {ago(f.fetchedAtUtc)}</span>
    : <span className="muted">{t('live price', 'cena na żywo')}, {ago(f.fetchedAtUtc)}</span>
}

/** "−32% vs typical" – the deal badge, coloured by the verdict. */
export function DealBadge({ price, rating }: { price: number | null; rating: Fare['rating'] }) {
  const pct = dealPercent(price, rating.median)
  const hint = rating.verdict === 'Unknown'
    ? t(`Not enough prices in this route's history yet (${rating.count}) – the rating appears after more searches.`, `Za mało cen w historii tej trasy (${rating.count}) – ocena pojawi się po kolejnych wyszukiwaniach.`)
    : t(`Cheaper than ${rating.cheaperThan}% of ${rating.count} prices on this route (±30 days). Typically ${pln(rating.median)}, usually ${pln(rating.p25)}–${pln(rating.p75)}.`,
        `Taniej niż ${rating.cheaperThan}% z ${rating.count} cen na tej trasie (±30 dni). Zwykle ${pln(rating.median)}, przeważnie ${pln(rating.p25)}–${pln(rating.p75)}.`)
  const text = rating.verdict === 'Unknown' ? verdictLabel.Unknown
    : pct != null && Math.abs(pct) >= 5 ? `${pct > 0 ? '−' : '+'}${Math.abs(pct)}% ${t('vs typical', 'wobec typowej')} · ${verdictLabel[rating.verdict]}` : verdictLabel[rating.verdict]
  return <span className={`deal ${rating.verdict.toLowerCase()}`} title={hint}>{text}</span>
}

/** One flight as a boarding pass: route codes, date and times; the stub has the price, the deal badge and where to book. */
export function DealCard({ f, onPrices }: { f: Fare; onPrices?: () => void }) {
  return (
    <Pass tone={f.rating.verdict.toLowerCase()} label={`${f.to.city || f.to.name}`}
      main={<>
        <div className="pass-head"><Airline f={f} /><Source f={f} /></div>
        <PassRoute from={f.from} to={f.to} />
        <FlightFields f={f} />
        <CompareLinks links={f.compare} />
      </>}
      stub={<>
        <small className="stub-k">{t('Price', 'Cena')}{f.currency !== 'PLN' ? ` · ${f.price} ${f.currency}` : ''}</small>
        <b className="price-big">{pln(f.pln)}</b>
        <DealBadge price={f.pln} rating={f.rating} />
        <a className="btn primary" href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)} <External size={15} /></a>
        <WatchStar fares={[f]} title={`${f.from.city || f.from.iata} → ${f.to.city || f.to.iata}`} />
        {onPrices && <button type="button" className="btn" onClick={onPrices}><Calendar size={15} /> {t('Price calendar', 'Kalendarz cen')}</button>}
      </>} />
  )
}

/** A compact flight line (under a calendar day). */
export function FareLine({ f, pick }: { f: Fare; pick?: React.ReactNode }) {
  return (
    <li className="fare-line">
      <div>
        <div><Times f={f} /></div>
        <div className="small"><Airline f={f} /> · <Source f={f} /></div>
      </div>
      <div className="fare-line-side">
        <b className="price">{pln(f.pln)}</b>
        <DealBadge price={f.pln} rating={f.rating} />
        <a href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)} <Arrow size={14} /></a>
        <WatchStar fares={[f]} title={`${f.from.city || f.from.iata} → ${f.to.city || f.to.iata}`} />
        {pick}
      </div>
      <CompareLinks links={f.compare} />
    </li>
  )
}

/** "Check the live price" on comparison sites – for prices seen on Aviasales, which may be days old. */
export function CompareLinks({ links }: { links: LinkItem[] | null }) {
  if (!links?.length) return null
  return (
    <nav className="compare small" aria-label={t('Check the live price', 'Sprawdź aktualną cenę')}>
      <span className="muted">{t('Check the live price:', 'Sprawdź aktualną cenę:')}</span>
      {links.map(l => <a key={l.name} href={l.url} target="_blank" rel="noreferrer">{l.name} <External size={12} /></a>)}
    </nav>
  )
}
