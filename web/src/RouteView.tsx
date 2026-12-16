import { useMemo, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { longDay, monthName, months, place, pln } from './format'
import { FareLine } from './FareRow'
import { Arrow, Back, Calendar as CalIcon, Landing, Plane, Swap, TakeOff } from './icons'
import type { Airport, Fare, Origin, Stats } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'
import { pl, t } from './i18n'

/** A month-long price calendar for a route in both directions, each day rated against the typical price. */
export function RouteView({ origin: from, dest, setDest, setOrigin, initialMonth }: {
  origin: Origin; dest: Airport | null; setDest: (a: Airport) => void; setOrigin: (o: Origin) => void; initialMonth?: string
}) {
  const origin = from.airport
  const [month, setMonth] = useState(initialMonth || months()[0])
  const { data, error, loading } = usePolling(dest ? `${origin.iata}:${dest.iata}:${month}` : null,
    () => api.month(origin.iata, dest!.iata, month))

  return (
    <>
      <div className="search-row">
        <AirportPicker label={t('To', 'Dokąd')} value={dest ? { airport: dest, only: false } : null} onChange={o => setDest(o.airport)} placeholder={t('e.g. Barcelona, LIS', 'np. Barcelona, LIS')} cities={false} />
        <div className="field"><span><CalIcon size={16} /> {t('Month', 'Miesiąc')}</span>
          <MonthStepper month={month} onMonth={setMonth} />
        </div>
        {dest && <button type="button" className="btn swap" onClick={() => { const o = origin; setOrigin({ airport: dest, only: false }); setDest(o) }} title={t('Swap direction', 'Zamień kierunek')}><Swap size={16} /> {t('swap', 'zamień')}</button>}
        {dest && <ShareButton title={`${origin.city} – ${dest.city}: ${t('prices', 'ceny')}`} url={() => shareUrl(from, { tab: 'route', to: dest, month })} />}
      </div>
      {!dest && <p className="muted">{t('Pick where you want to fly – or click a destination in Explore.', 'Wybierz, dokąd chcesz lecieć – albo kliknij kierunek w zakładce Odkrywaj.')}</p>}
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">{t('Checking prices for', 'Sprawdzam ceny:')} {monthName(month)}…</p>}
      {data && dest && (
        <>
          {data.notes.filter(n => data.routeKnown || !(n.startsWith('No airline we check') || n.startsWith('Żadna ze sprawdzanych'))).map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {data.routeKnown ? (
            <>
              <Calendar icon={<TakeOff />} title={`${place(origin)} → ${place(dest)}`} month={month} fares={data.outbound} stats={data.outboundStats}
                next={data.nextOutbound} onMonth={setMonth} />
              <Calendar icon={<Landing />} title={`${place(dest)} → ${place(origin)}`} month={month} fares={data.inbound} stats={data.inboundStats}
                next={data.nextInbound} onMonth={setMonth} />
              <div className="month-foot"><MonthStepper month={month} onMonth={m => { setMonth(m); window.scrollTo({ top: 0 }) }} labels /></div>
            </>
          ) : (
            <section className="card empty-route">
              <h2 className="with-icon"><Plane /> {t(`No direct flights between ${origin.city} and ${dest.city}`, `Brak lotów bezpośrednich ${origin.city} – ${dest.city}`)}</h2>
              <p className="muted">{t('None of the airlines we check (Ryanair, Wizz Air and others seen on Aviasales) flies this route directly.', 'Żadna ze sprawdzanych linii (Ryanair, Wizz Air i inne widziane na Aviasales) nie lata tą trasą bezpośrednio.')}
                {' '}{t('See', 'Zobacz zakładkę')} <b>{t('Explore', 'Odkrywaj')}</b> {t(`for every place you can reach directly from ${origin.city}.`, `– wszystkie miejsca, do których dolecisz bezpośrednio z miasta ${origin.city}.`)}</p>
            </section>
          )}
        </>
      )}
    </>
  )
}

function Calendar({ icon, title, month, fares, stats, next, onMonth }: {
  icon: React.ReactNode; title: string; month: string; fares: Fare[]; stats: Stats | null; next: string | null; onMonth: (m: string) => void
}) {
  const [picked, setPicked] = useState<string | null>(null)
  const byDay = useMemo(() => {
    const m = new Map<string, Fare[]>()
    for (const f of fares) {
      const d = f.departure.slice(0, 10)
      m.set(d, [...(m.get(d) ?? []), f].sort((a, b) => (a.pln ?? 1e9) - (b.pln ?? 1e9)))
    }
    return m
  }, [fares])
  const first = new Date(`${month}-01T12:00:00`)
  const days = new Date(first.getFullYear(), first.getMonth() + 1, 0).getDate()
  const lead = (first.getDay() + 6) % 7
  const cells = [...Array(lead).fill(null), ...Array.from({ length: days }, (_, i) => `${month}-${String(i + 1).padStart(2, '0')}`)]

  return (
    <section className="card">
      <h2 className="with-icon">{icon} {title}</h2>
      {stats
        ? <p className="small stats">{t('Cheapest', 'Najtaniej')} <b className="great-text">{pln(stats.min)}</b> · {t('typically', 'zwykle')} <b>{pln(stats.median)}</b> ({t('usually', 'przeważnie')} {pln(stats.p25)}–{pln(stats.p75)}) · {t('most expensive', 'najdrożej')} {pln(stats.max)} <span className="muted">– {t(`from ${stats.count} prices this month`, `z ${stats.count} cen w tym miesiącu`)}</span></p>
        : next
          ? <p className="next-flight">{t('No flights this month.', 'Brak lotów w tym miesiącu.')} <b>{t('Nearest flight:', 'Najbliższy lot:')} {longDay(next)} {next.slice(0, 4)}</b>
              {next.slice(0, 7) !== month && months().includes(next.slice(0, 7)) &&
                <button type="button" className="btn" onClick={() => onMonth(next.slice(0, 7))}>{t('Show', 'Pokaż')} {monthName(next.slice(0, 7))} <Arrow size={14} /></button>}</p>
          : <p className="muted">{t('No flights this month, and none found in the next 12 months.', 'Brak lotów w tym miesiącu i w kolejnych 12 miesiącach.')}</p>}
      <div className="calendar" role="grid" aria-label={title}>
        {(pl ? ['Pn', 'Wt', 'Śr', 'Cz', 'Pt', 'So', 'Nd'] : ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']).map(d => <div key={d} className="dow">{d}</div>)}
        {cells.map((d, i) => {
          if (!d) return <div key={`x${i}`} />
          const list = byDay.get(d)
          const best = list?.[0]
          return (
            <button key={d} type="button" role="gridcell" disabled={!best}
              className={`cell ${best ? best.rating.verdict.toLowerCase() : 'none'} ${picked === d ? 'picked' : ''}`}
              onClick={() => setPicked(picked === d ? null : d)} aria-label={`${longDay(d)}${best ? `, ${t('from', 'od')} ${pln(best.pln)}` : `, ${t('no flights', 'brak lotów')}`}`}>
              <span className="n">{Number(d.slice(8))}</span>
              {best && <b>{pln(best.pln)}</b>}
              {list && <span className="dots">{[...new Set(list.map(f => f.color))].map(c => <i key={c} style={{ background: c }} />)}</span>}
            </button>
          )
        })}
      </div>
      {picked && byDay.get(picked) && (
        <>
          <h3>{longDay(picked)}</h3>
          <ul className="fare-lines">{byDay.get(picked)!.map(f => <FareLine key={f.airline + f.from.iata + f.departure} f={f} />)}</ul>
        </>
      )}
    </section>
  )
}

/** The month select with previous / next arrows – e.g. a flight on the 31st and the return early next month. */
function MonthStepper({ month, onMonth, labels }: { month: string; onMonth: (m: string) => void; labels?: boolean }) {
  const all = months()
  const i = all.indexOf(month)
  const prev = i > 0 ? all[i - 1] : null
  const next = i >= 0 && i < all.length - 1 ? all[i + 1] : null
  return (
    <span className="month-stepper">
      <button type="button" className="btn" disabled={!prev} onClick={() => prev && onMonth(prev)}
        aria-label={prev ? `${t('Previous month', 'Poprzedni miesiąc')}: ${monthName(prev)}` : t('Previous month', 'Poprzedni miesiąc')}>
        <Back size={15} />{labels && prev && <> {monthName(prev)}</>}
      </button>
      {!labels && (
        <select value={month} onChange={e => onMonth(e.target.value)} aria-label={t('Month', 'Miesiąc')}>
          {all.map(m => <option key={m} value={m}>{monthName(m)}</option>)}
        </select>
      )}
      <button type="button" className="btn" disabled={!next} onClick={() => next && onMonth(next)}
        aria-label={next ? `${t('Next month', 'Następny miesiąc')}: ${monthName(next)}` : t('Next month', 'Następny miesiąc')}>
        {labels && next && <>{monthName(next)} </>}<Arrow size={15} />
      </button>
    </span>
  )
}
