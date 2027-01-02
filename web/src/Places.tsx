import { AirportPicker } from './AirportPicker'
import { country } from './format'
import type { Airport, Origin } from './types'
import { t } from './i18n'

/** Where you fly from or back to: a whole country, a city or one airport (± km around it), or – for the way back – the same as the way out. */
export type Side =
  | { kind: 'same' }
  | { kind: 'country'; cc: string }
  | { kind: 'city'; airport: Airport; only: boolean; km: number }

export const parseSide = (s: string, fallback: Side): Side => {
  if (/^[A-Z]{2}$/.test(s)) return { kind: 'country', cc: s }   // the older setting: just a country
  try { const v = JSON.parse(s); return v?.kind ? v as Side : fallback } catch { return fallback }
}

/** Query parameters of a side, e.g. from=PL or fromCity=WAW&fromOnly=false&fromKm=200; nothing for "same". */
export const sideQuery = (prefix: 'from' | 'to', s: Side) =>
  s.kind === 'country' ? `&${prefix}=${s.cc}`
    : s.kind === 'city' ? `&${prefix}City=${s.airport.iata}&${prefix}Only=${s.only}&${prefix}Km=${s.km}`
    : ''

export const sideText = (s: Side, out?: Side): string =>
  s.kind === 'same' ? (out ? `${t('the same city', 'to samo miasto')} (${sideText(out)})` : t('the same city', 'to samo miasto'))
    : s.kind === 'country' ? country(s.cc)
    : `${s.only ? `${s.airport.name} (${s.airport.iata})` : s.airport.city || s.airport.name}${s.km > 0 ? ` ± ${s.km} km` : ''}`

/** Does this side agree with the airport the other tabs search from? */
export const agrees = (s: Side, a: Airport) => s.kind === 'same' || (s.kind === 'country' ? s.cc === a.country : s.airport.cityKey === a.cityKey)

const KMS = [0, 100, 200, 300, 500]

/**
 * One side of the trip: a select (countries, "a city or airport…" and – for the way back – "same as the way out")
 * and, for a city, a combo box to type it into with the distance around it.
 */
export function PlacePicker({ label, value, onChange, countries, home, back }: {
  label: string; value: Side; onChange: (s: Side) => void; countries: string[]; home: Airport; back?: boolean
}) {
  const choice = value.kind === 'country' ? value.cc : value.kind
  const pick = (v: string) =>
    v === 'same' ? onChange({ kind: 'same' })
      : v === 'city' ? onChange({ kind: 'city', airport: value.kind === 'city' ? value.airport : home, only: false, km: 0 })
      : onChange({ kind: 'country', cc: v })
  return (
    <div className="place-side">
      <label className="field"><span>{label}</span>
        <select value={choice} onChange={e => pick(e.target.value)} aria-label={label}>
          {back && <option value="same">{t('The same city I fly from', 'To samo miasto, z którego lecę')}</option>}
          <option value="city">{t('A city or airport (type it)…', 'Miasto lub lotnisko (wpisz je)…')}</option>
          <optgroup label={back ? t('Any airport in', 'Dowolne lotnisko w kraju') : t('Every airport in', 'Każde lotnisko w kraju')}>
            {countries.map(c => <option key={c} value={c}>{country(c)}</option>)}
          </optgroup>
        </select>
      </label>
      {value.kind === 'city' && (
        <>
          <AirportPicker label={`${label}: ${t('city or airport', 'miasto lub lotnisko')}`} value={{ airport: value.airport, only: value.only }}
            onChange={(o: Origin) => onChange({ ...value, airport: o.airport, only: o.only })} />
          <label className="field"><span>{t('Around it', 'Wokół')}</span>
            <select value={value.km} onChange={e => onChange({ ...value, km: Number(e.target.value) })} aria-label={`${label}: ${t('around it', 'wokół')}`}>
              {KMS.map(k => <option key={k} value={k}>{k === 0 ? t('Only there', 'Tylko tam') : `± ${k} km`}</option>)}
            </select>
          </label>
        </>
      )}
    </div>
  )
}
