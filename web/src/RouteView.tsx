import { useMemo, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { longDay, monthName, months, place, pln } from './format'
import { FareLine } from './FareRow'
import { Arrow, Back, Calendar as CalIcon, Landing, Plane, Swap, TakeOff } from './icons'
import type { Airport, Fare, Origin, Stats } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'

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
        <AirportPicker label="To" value={dest ? { airport: dest, only: false } : null} onChange={o => setDest(o.airport)} placeholder="e.g. Barcelona, LIS" cities={false} />
        <div className="field"><span><CalIcon size={16} /> Month</span>
          <MonthStepper month={month} onMonth={setMonth} />
        </div>
        {dest && <button type="button" className="btn swap" onClick={() => { const o = origin; setOrigin({ airport: dest, only: false }); setDest(o) }} title="Swap direction"><Swap size={16} /> swap</button>}
        {dest && <ShareButton title={`${origin.city} – ${dest.city} prices`} url={() => shareUrl(from, { tab: 'route', to: dest, month })} />}
      </div>
      {!dest && <p className="muted">Pick where you want to fly – or click a destination in Explore.</p>}
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">Checking prices for {monthName(month)}…</p>}
      {data && dest && (
        <>
          {data.notes.filter(n => data.routeKnown || !n.startsWith('No airline we check')).map(n => <p key={n} className="note">⚠️ {n}</p>)}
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
              <h2 className="with-icon"><Plane /> No direct flights between {origin.city} and {dest.city}</h2>
              <p className="muted">None of the airlines we check (Ryanair, Wizz Air and others seen on Aviasales) flies this route directly.
                See <b>Explore</b> for every place you can reach directly from {origin.city}.</p>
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
        ? <p className="small stats">Cheapest <b className="great-text">{pln(stats.min)}</b> · typically <b>{pln(stats.median)}</b> (usually {pln(stats.p25)}–{pln(stats.p75)}) · most expensive {pln(stats.max)} <span className="muted">– from {stats.count} prices this month</span></p>
        : next
          ? <p className="next-flight">No flights this month. <b>Nearest flight: {longDay(next)} {next.slice(0, 4)}</b>
              {next.slice(0, 7) !== month && months().includes(next.slice(0, 7)) &&
                <button type="button" className="btn" onClick={() => onMonth(next.slice(0, 7))}>Show {monthName(next.slice(0, 7))} <Arrow size={14} /></button>}</p>
          : <p className="muted">No flights this month, and none found in the next 12 months.</p>}
      <div className="calendar" role="grid" aria-label={title}>
        {['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun'].map(d => <div key={d} className="dow">{d}</div>)}
        {cells.map((d, i) => {
          if (!d) return <div key={`x${i}`} />
          const list = byDay.get(d)
          const best = list?.[0]
          return (
            <button key={d} type="button" role="gridcell" disabled={!best}
              className={`cell ${best ? best.rating.verdict.toLowerCase() : 'none'} ${picked === d ? 'picked' : ''}`}
              onClick={() => setPicked(picked === d ? null : d)} aria-label={`${longDay(d)}${best ? `, from ${pln(best.pln)}` : ', no flights'}`}>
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
        aria-label={prev ? `Previous month: ${monthName(prev)}` : 'Previous month'}>
        <Back size={15} />{labels && prev && <> {monthName(prev)}</>}
      </button>
      {!labels && (
        <select value={month} onChange={e => onMonth(e.target.value)} aria-label="Month">
          {all.map(m => <option key={m} value={m}>{monthName(m)}</option>)}
        </select>
      )}
      <button type="button" className="btn" disabled={!next} onClick={() => next && onMonth(next)}
        aria-label={next ? `Next month: ${monthName(next)}` : 'Next month'}>
        {labels && next && <>{monthName(next)} </>}<Arrow size={15} />
      </button>
    </span>
  )
}
