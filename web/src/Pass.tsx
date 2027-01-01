import { country, day, landing, time } from './format'
import { Flag } from './Flag'
import { Plane } from './icons'
import type { Airport, Fare } from './types'
import { t } from './i18n'

/**
 * A boarding pass: the main part (route, date, times) and – behind a perforation – the stub with the price and the buttons.
 * tone: the price verdict (great / good / typical / expensive) or "trip" – the colour of the strip on the left.
 */
export function Pass({ tone, label, main, stub }: { tone: string; label?: string; main: React.ReactNode; stub: React.ReactNode }) {
  return (
    <li className={`pass ${tone}`} aria-label={label}>
      <div className="pass-main">{main}</div>
      <div className="pass-stub">{stub}</div>
    </li>
  )
}

/** "WMI ✈ BGY" with the cities under the codes – the big line of a boarding pass. */
export function PassRoute({ from, to }: { from: Airport; to: Airport }) {
  return (
    <div className="pass-route">
      <span className="pass-end"><b className="code">{from.iata}</b><small>{from.city || from.name}</small></span>
      <span className="pass-line" aria-hidden="true"><Plane size={18} /></span>
      <span className="pass-end to">
        <b className="code">{to.iata}</b>
        <small><Flag code={to.country} /> {to.city || to.name}, {country(to.country)}</small>
      </span>
    </div>
  )
}

/** Small caption over a value, like the fields of a boarding pass (DATE / DEPARTS / ARRIVES). */
export function Field({ k, children }: { k: string; children: React.ReactNode }) {
  return <span className="pass-field"><small>{k}</small><b>{children}</b></span>
}

/** Date and times of one flight as pass fields; Wizz Air's day prices may list several departures. */
export function FlightFields({ f }: { f: Fare }) {
  const many = f.times && f.times.length > 1
  return (
    <div className="pass-fields">
      <Field k={t('Date', 'Data')}>{day(f.departure)}</Field>
      {many
        ? <Field k={t('Departures', 'Wyloty')}>{f.times!.join(` ${t('or', 'albo')} `)}</Field>
        : <>
            <Field k={t('Departs', 'Wylot')}>{f.times?.[0] ?? time(f.departure)}</Field>
            {f.arrival && <Field k={t('Arrives', 'Przylot')}>{landing(f)}</Field>}
          </>}
      {f.flightNumber && <Field k={t('Flight', 'Lot')}>{f.flightNumber}</Field>}
    </div>
  )
}

/** One leg of a trip as a line of the pass: OUT / BACK, day and times, route, airline and – when sold separately – its price. */
export function LegRow({ k, f, price }: { k: string; f: Fare; price?: string }) {
  const times = f.times && f.times.length > 1 ? `${f.times.join(` ${t('or', 'albo')} `)}` : `${f.times?.[0] ?? time(f.departure)}${f.arrival ? `–${landing(f)}` : ''}`
  return (
    <div className="pass-leg">
      <small>{k}</small>
      <b className="mono">{day(f.departure)}</b>
      <span className="mono">{times}</span>
      <span className="mono">{f.from.iata}→{f.to.iata}</span>
      <span className="airline"><i style={{ background: f.color }} />{f.airlineName}{price ? ` · ${price}` : ''}</span>
    </div>
  )
}
