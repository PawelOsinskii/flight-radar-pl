import { useEffect, useMemo, useRef, useState } from 'react'
import { CONTINENTS, continentOf, type Continent } from './continents'
import { country } from './format'
import { Flag } from './Flag'
import { Close, Filter, List, MapIcon } from './icons'
import { lang, t } from './i18n'

export type Place = { continents: Continent[]; countries: string[] }
export const anyPlace: Place = { continents: [], countries: [] }

/** No choice – everything; otherwise a country matches when it is picked or its continent is. */
export const matches = (p: Place, countryCode: string) =>
  (p.continents.length === 0 && p.countries.length === 0)
  || p.countries.includes(countryCode)
  || p.continents.some(c => continentOf(countryCode) === c)

const toggle = <T,>(list: T[], x: T) => (list.includes(x) ? list.filter(y => y !== x) : [...list, x])

/** Where to: continent chips and a multi-select list of countries (with counts from the current results). */
export function PlaceFilter({ value, onChange, countryCodes }: { value: Place; onChange: (p: Place) => void; countryCodes: string[] }) {
  const [open, setOpen] = useState(false)
  const [q, setQ] = useState('')
  const box = useRef<HTMLDivElement>(null)
  const button = useRef<HTMLButtonElement>(null)

  useEffect(() => {
    if (!open) return
    const close = (e: MouseEvent) => { if (!box.current?.contains(e.target as Node)) setOpen(false) }
    const esc = (e: KeyboardEvent) => { if (e.key === 'Escape') { setOpen(false); button.current?.focus() } }
    document.addEventListener('mousedown', close)
    document.addEventListener('keydown', esc)
    return () => { document.removeEventListener('mousedown', close); document.removeEventListener('keydown', esc) }
  }, [open])

  const counts = useMemo(() => {
    const m = new Map<string, number>()
    for (const c of countryCodes) m.set(c, (m.get(c) ?? 0) + 1)
    return m
  }, [countryCodes])
  const continents = CONTINENTS.map(c => ({ ...c, n: [...counts].filter(([code]) => continentOf(code) === c.id).reduce((s, [, n]) => s + n, 0) }))
    .filter(c => c.n > 0 || value.continents.includes(c.id))
  const countries = [...counts].sort((a, b) => country(a[0]).localeCompare(country(b[0]), lang))
    .filter(([c]) => !q || country(c).toLowerCase().includes(q.toLowerCase()))
  const active = value.continents.length + value.countries.length > 0

  return (
    <div className="place-filter">
      <div className="chips" role="group" aria-label={t('Continents', 'Kontynenty')}>
        {continents.map(c => (
          <button key={c.id} type="button" className="chip" aria-pressed={value.continents.includes(c.id)}
            onClick={() => onChange({ ...value, continents: toggle(value.continents, c.id) })}>
            <span aria-hidden>{c.icon}</span> {c.name} <small>{c.n}</small>
          </button>
        ))}
        <div className="dropdown" ref={box}>
          <button ref={button} type="button" className="chip" aria-expanded={open} aria-pressed={value.countries.length > 0} onClick={() => setOpen(!open)}>
            <Filter size={16} /> {t('Countries', 'Kraje')}{value.countries.length > 0 ? ` (${value.countries.length})` : ''}
          </button>
          {open && (
            <div className="popover" role="dialog" aria-label={t('Countries', 'Kraje')}>
              <input placeholder={t('Find a country', 'Szukaj kraju')} value={q} onChange={e => setQ(e.target.value)} aria-label={t('Find a country', 'Szukaj kraju')} autoFocus />
              <ul>
                {countries.map(([c, n]) => (
                  <li key={c}>
                    <label>
                      <input type="checkbox" checked={value.countries.includes(c)} onChange={() => onChange({ ...value, countries: toggle(value.countries, c) })} />
                      <Flag code={c} /> {country(c)} <small>{n}</small>
                    </label>
                  </li>
                ))}
              </ul>
              <button type="button" className="btn primary popover-done" onClick={() => { setOpen(false); button.current?.focus() }}>{t('Show results', 'Pokaż wyniki')}</button>
            </div>
          )}
        </div>
        {active && <button type="button" className="chip ghost" onClick={() => onChange(anyPlace)}><Close size={14} /> {t('Clear', 'Wyczyść')}</button>}
      </div>
      {value.countries.length > 0 && (
        <div className="picked">
          {value.countries.map(c => (
            <button key={c} type="button" className="tag" onClick={() => onChange({ ...value, countries: value.countries.filter(x => x !== c) })}
              aria-label={`${t('Remove', 'Usuń')} ${country(c)}`}><Flag code={c} /> {country(c)} <Close size={12} /></button>
          ))}
        </div>
      )}
    </div>
  )
}

export type View = 'list' | 'map'

/** Sorting and the list / map switch. */
export function Toolbar<S extends string>({ sort, sorts, onSort, view, onView, children }: {
  sort: S; sorts: [S, string][]; onSort: (s: S) => void; view: View; onView: (v: View) => void; children?: React.ReactNode
}) {
  return (
    <div className="toolbar">
      <div className="toolbar-text">{children}</div>
      <label className="inline">{t('Sort', 'Sortuj')}
        <select value={sort} onChange={e => onSort(e.target.value as S)} aria-label={t('Sort', 'Sortuj')}>
          {sorts.map(([id, name]) => <option key={id} value={id}>{name}</option>)}
        </select>
      </label>
      <div className="segmented" role="group" aria-label={t('View', 'Widok')}>
        <button type="button" aria-pressed={view === 'list'} onClick={() => onView('list')}><List size={16} /> {t('List', 'Lista')}</button>
        <button type="button" aria-pressed={view === 'map'} onClick={() => onView('map')}><MapIcon size={16} /> {t('Map', 'Mapa')}</button>
      </div>
    </div>
  )
}

/** Remembers a small UI choice (sort, view) between visits. */
export function useStored<T extends string>(key: string, initial: T) {
  const [v, setV] = useState<T>(() => (localStorage.getItem(key) as T | null) ?? initial)
  return [v, (x: T) => { setV(x); localStorage.setItem(key, x) }] as const
}
