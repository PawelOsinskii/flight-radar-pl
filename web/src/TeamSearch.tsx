import { useId, useMemo, useState } from 'react'
import { country } from './format'
import { Flag } from './Flag'
import { Ball } from './icons'
import type { Team } from './types'
import { t } from './i18n'

/** Without accents and capitals, so "atletico" finds Atlético and "slask" finds Śląsk. */
export const plain = (s: string) => s.normalize('NFD').replace(/\p{M}/gu, '').toLowerCase().replace(/ł/g, 'l').replace(/ø/g, 'o').replace(/ß/g, 'ss')

/** Of two clubs that fit alike, the one from a league most people fly to comes first (Inter Milan before Inter Turku). */
const BIG = ['GB-ENG', 'ES', 'IT', 'DE', 'FR', 'PL']

/** Clubs whose name or city has the typed words; names that start with them first. */
export function findTeams(teams: Team[], typed: string): Team[] {
  const q = plain(typed.trim())
  if (q.length < 2) return []
  const words = q.split(/\s+/)
  const rank = (x: Team) => { const n = plain(x.name); return n === q ? 0 : n.startsWith(q) ? 1 : n.split(/\s+/).some(w => w.startsWith(q)) ? 2 : n.includes(q) ? 3 : 4 }
  return teams.filter(x => { const all = plain(`${x.name} ${x.city ?? ''}`); return words.every(w => all.includes(w)) })
    .sort((a, b) => rank(a) - rank(b) || Number(!BIG.includes(a.country)) - Number(!BIG.includes(b.country)) || a.name.localeCompare(b.name)).slice(0, 12)
}

/** Type a club instead of looking for its country first. */
export function TeamSearch({ teams, onPick }: { teams: Team[]; onPick: (t: Team) => void }) {
  const id = useId()
  const [text, setText] = useState('')
  const [active, setActive] = useState(0)
  const found = useMemo(() => findTeams(teams, text), [teams, text])
  const pick = (x: Team) => { onPick(x); setText('') }
  const typed = text.trim().length >= 2
  return (
    <div className="picker team-search">
      <label htmlFor={id}>{t('Find a club', 'Znajdź klub')}</label>
      <div className="picker-field">
        <Ball size={18} />
        <input id={id} value={text} placeholder={t('Type a name, e.g. Liverpool', 'Wpisz nazwę, np. Liverpool')} autoComplete="off" disabled={teams.length === 0}
          role="combobox" aria-expanded={typed} aria-controls={`${id}-list`} aria-autocomplete="list"
          onFocus={e => { if (window.innerWidth <= 600) e.target.closest('.picker')?.scrollIntoView({ block: 'start', behavior: 'smooth' }) }}   // room for the list above the keyboard
          onChange={e => { setText(e.target.value); setActive(0) }}
          onKeyDown={e => {
            if (e.key === 'ArrowDown') { e.preventDefault(); setActive(a => Math.min(a + 1, found.length - 1)) }
            else if (e.key === 'ArrowUp') { e.preventDefault(); setActive(a => Math.max(a - 1, 0)) }
            else if (e.key === 'Enter' && found[active]) { e.preventDefault(); pick(found[active]) }
            else if (e.key === 'Escape') setText('')
          }} />
      </div>
      {typed && (
        <ul className="suggestions" id={`${id}-list`} role="listbox" aria-label={t('Clubs found', 'Znalezione kluby')}>
          {found.length === 0 && <li className="muted empty">{t('No such club here – try “Any city” and type where the match is.', 'Nie mamy takiego klubu – wybierz „Dowolne miasto” i wpisz, gdzie jest mecz.')}</li>}
          {found.map((x, i) => (
            <li key={x.id}>
              <button type="button" role="option" aria-selected={i === active} onMouseMove={() => setActive(i)} onClick={() => pick(x)}>
                <Flag code={x.country} /><span><b>{x.name}</b><small>{[x.city, x.league, x.country.includes('-') ? '' : country(x.country)].filter(Boolean).join(' · ')}</small></span>
              </button>
            </li>
          ))}
        </ul>
      )}
    </div>
  )
}
