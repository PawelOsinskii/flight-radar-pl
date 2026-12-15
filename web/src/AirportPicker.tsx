import { useEffect, useState } from 'react'
import { api } from './api'
import { country, flag, place } from './format'
import type { Airport } from './types'

/** Wyszukiwarka lotniska: kod, miasto (także po polsku: „walencja”) albo nazwa. */
export function AirportPicker({ label, value, onChange, placeholder }: {
  label: string; value: Airport | null; onChange: (a: Airport) => void; placeholder?: string
}) {
  const [text, setText] = useState(value ? place(value) : '')
  const [found, setFound] = useState<Airport[]>([])
  const [open, setOpen] = useState(false)

  useEffect(() => { setText(value ? place(value) : '') }, [value])

  useEffect(() => {
    if (!open || text.trim().length < 2) { setFound([]); return }
    const t = setTimeout(() => api.search(text).then(setFound).catch(() => setFound([])), 200)
    return () => clearTimeout(t)
  }, [text, open])

  return (
    <div className="picker">
      <label>
        {label}
        <input value={text} placeholder={placeholder ?? 'miasto albo kod, np. Walencja, DUB'} aria-label={label}
          onFocus={e => { setOpen(true); e.target.select() }}
          onChange={e => { setText(e.target.value); setOpen(true) }}
          onBlur={() => setTimeout(() => { setOpen(false); setText(value ? place(value) : '') }, 150)} />
      </label>
      {open && found.length > 0 && (
        <ul className="suggestions" role="listbox" aria-label={`${label} – podpowiedzi`}>
          {found.map(a => (
            <li key={a.iata}>
              <button type="button" role="option" aria-selected={false} onMouseDown={e => e.preventDefault()}
                onClick={() => { onChange(a); setOpen(false) }}>
                <b>{flag(a.country)} {a.city || a.name} ({a.iata})</b>
                <small>{a.name}, {country(a.country)}</small>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
