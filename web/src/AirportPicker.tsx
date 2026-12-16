import { useEffect, useId, useMemo, useRef, useState } from 'react'
import { api } from './api'
import { country } from './format'
import { Flag } from './Flag'
import { Pin } from './icons'
import type { Airport, Origin } from './types'
import { t } from './i18n'

type Entry = { key: string; origin: Origin; title: string; sub: string; city: boolean }

const norm = (s: string) => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase()

/** Whole-city entries ("Warsaw – all airports") before the single airports of cities with several airports. */
function entries(airports: Airport[], groups: Map<string, Airport[]>): Entry[] {
  const out: Entry[] = []
  const done = new Set<string>()
  for (const a of airports) {
    const group = groups.get(a.cityKey) ?? [a]
    if (group.length > 1 && !done.has(a.cityKey)) {
      done.add(a.cityKey)
      out.push({ key: `city:${a.cityKey}`, origin: { airport: group[0], only: false }, city: true,
        title: t(`${a.city} – all airports`, `${a.city} – wszystkie lotniska`), sub: `${group.map(g => g.iata).join(', ')} · ${country(a.country)}` })
    }
    out.push({ key: a.iata, origin: { airport: a, only: group.length > 1 }, city: false,
      title: `${a.city || a.name} (${a.iata})`, sub: `${a.name} · ${country(a.country)}` })
  }
  return out
}

export const originText = (o: Origin | null, cityAirports: Airport[] = []) => {
  if (!o) return ''
  const a = o.airport
  if (!o.only && cityAirports.length > 1) return `${a.city} – ${t('all airports', 'wszystkie lotniska')} (${cityAirports.map(c => c.iata).join(', ')})`
  return o.only ? `${a.name} (${a.iata})` : `${a.city || a.name} (${a.iata})`
}

/**
 * Airport combo box: opens with the airline airports (A–Z), typing filters them; from 3 characters it also searches
 * all 4 000 airports (English or Polish names). A city with several airports can be picked whole or one airport at a time.
 */
export function AirportPicker({ label, value, text: shown, onChange, placeholder, cities = true }: {
  label: string; value: Origin | null; text?: string; onChange: (o: Origin) => void; placeholder?: string; cities?: boolean
}) {
  const id = useId()
  const [listed, setListed] = useState<Airport[]>([])
  const [found, setFound] = useState<Airport[]>([])
  const [text, setText] = useState('')
  const [open, setOpen] = useState(false)
  const [active, setActive] = useState(0)
  const list = useRef<HTMLUListElement>(null)
  const closing = useRef<ReturnType<typeof setTimeout>>(undefined)   // the list closes a moment after blur, so a click on it still counts
  const display = shown ?? originText(value)

  useEffect(() => { api.listed().then(setListed).catch(() => setListed([])) }, [])
  useEffect(() => { if (!open) setText(display) }, [display, open])

  const typed = open && text !== display ? text.trim() : ''
  useEffect(() => {
    if (typed.length < 3) { setFound([]); return }
    const t = setTimeout(() => api.search(typed).then(setFound).catch(() => setFound([])), 200)
    return () => clearTimeout(t)
  }, [typed])

  const groups = useMemo(() => Map.groupBy(listed, a => a.cityKey), [listed])
  const options = useMemo(() => {
    const q = norm(typed)
    const local = q ? listed.filter(a => norm(`${a.city} ${a.name} ${a.iata} ${country(a.country)}`).includes(q)) : listed
    const all = [...found, ...local.filter(a => !found.some(f => f.iata === a.iata))]
    const e = entries(all, groups)
    return cities ? e : e.filter(x => !x.city)
  }, [typed, listed, found, groups, cities])

  useEffect(() => { setActive(0) }, [typed])
  useEffect(() => { list.current?.querySelector(`[data-i="${active}"]`)?.scrollIntoView({ block: 'nearest' }) }, [active])

  const pick = (e: Entry) => { onChange(e.origin); setOpen(false); setText(e.title) }

  return (
    <div className="picker">
      <label htmlFor={id}>{label}</label>
      <div className="picker-field">
        <Pin size={18} />
        <input id={id} value={open ? text : display} placeholder={placeholder ?? t('Pick from the list or type a city / code', 'Wybierz z listy albo wpisz miasto / kod')}
          role="combobox" aria-expanded={open} aria-controls={`${id}-list`} aria-autocomplete="list" aria-label={label}
          onFocus={e => { clearTimeout(closing.current); setOpen(true); setText(display); e.target.select() }}
          onChange={e => { setText(e.target.value); setOpen(true) }}
          onKeyDown={e => {
            if (e.key === 'ArrowDown') { e.preventDefault(); setOpen(true); setActive(a => Math.min(a + 1, options.length - 1)) }
            else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(a => Math.max(a - 1, 0)) }
            else if (e.key === 'Enter' && open && options[active]) { e.preventDefault(); pick(options[active]) }
            else if (e.key === 'Escape') setOpen(false)
          }}
          onBlur={() => { closing.current = setTimeout(() => setOpen(false), 150) }} />
      </div>
      {open && (
        <ul className="suggestions" id={`${id}-list`} role="listbox" aria-label={`${label} – ${t('suggestions', 'podpowiedzi')}`} ref={list}>
          {options.length === 0 && <li className="muted empty">{typed.length > 0 && typed.length < 3 ? t('Type at least 3 characters to search all airports', 'Wpisz co najmniej 3 znaki, żeby szukać wśród wszystkich lotnisk') : t('No airports found', 'Nie znaleziono lotnisk')}</li>}
          {options.slice(0, 400).map((o, i) => (
            <li key={o.key}>
              <button type="button" role="option" aria-selected={i === active} data-i={i} className={o.city ? 'city' : o.origin.only ? 'sub' : ''}
                onMouseDown={e => e.preventDefault()} onMouseEnter={() => setActive(i)} onClick={() => pick(o)}>
                <Flag code={o.origin.airport.country} />
                <span><b>{o.title}</b><small>{o.sub}</small></span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
