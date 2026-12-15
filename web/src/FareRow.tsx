import { ago, country, flag, time } from './format'
import { RatingChip } from './RatingChip'
import type { Fare } from './types'

export const linkLabel = (f: Fare) =>
  f.airline === 'W6' || f.airline === 'W4' || f.airline === 'W9' ? 'Book on wizzair.com ↗'
    : ['FR', 'RK', 'AL', 'OE'].includes(f.airline) ? 'Book on ryanair.com ↗' : 'Check on Google Flights ↗'

export function Times({ f }: { f: Fare }) {
  if (f.times && f.times.length > 0)
    return <span>{f.from.iata} → {f.to.iata} · {f.times.length === 1 ? `departs ${f.times[0]}` : `departures ${f.times.join(', ')}`}</span>
  return <span>{f.from.iata} {time(f.departure)} → {f.to.iata} {time(f.arrival)}{f.flightNumber ? ` · ${f.flightNumber}` : ''}</span>
}

/** One flight: where, when, airline, price with rating and a link to the prefilled search on the airline's site. */
export function FareRow({ f, onPrices, showPlace = true }: { f: Fare; onPrices?: () => void; showPlace?: boolean }) {
  return (
    <li className="fare">
      <div className="fare-main">
        {showPlace && <b>{flag(f.to.country)} {f.to.city || f.to.name} <small>{country(f.to.country)}</small></b>}
        <div className="small"><Times f={f} /></div>
        <div className="small">
          <span className="badge" style={{ borderColor: f.color }}>{f.airlineName}</span>
          <span className="muted"> {f.source === 'Travelpayouts'
            ? <span title="The cheapest price seen in Aviasales searches – it may have changed since.">seen on Aviasales, {ago(f.fetchedAtUtc)}</span>
            : <>price from {ago(f.fetchedAtUtc)}</>}{f.currency !== 'PLN' ? ` · ${f.price} ${f.currency}` : ''}</span>
        </div>
      </div>
      <div className="fare-side">
        <RatingChip price={f.pln} rating={f.rating} />
        <a href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)}</a>
        {onPrices && <button type="button" className="link" onClick={onPrices}>Price calendar →</button>}
      </div>
    </li>
  )
}
