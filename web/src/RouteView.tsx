import { useMemo, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { isoDate, longDay, monthName, place, pln, today } from './format'
import { FareRow } from './FareRow'
import type { Airport, Fare, Stats } from './types'
import { usePolling } from './usePolling'

function months() {
  const d = today()
  return Array.from({ length: 12 }, (_, i) => isoDate(new Date(d.getFullYear(), d.getMonth() + i, 1)).slice(0, 7))
}

/** A month-long price calendar for a route in both directions, each day rated against the typical price. */
export function RouteView({ origin, dest, setDest, setOrigin }: {
  origin: Airport; dest: Airport | null; setDest: (a: Airport) => void; setOrigin: (a: Airport) => void
}) {
  const [month, setMonth] = useState(months()[0])
  const { data, error, loading } = usePolling(dest ? `${origin.iata}:${dest.iata}:${month}` : null,
    () => api.month(origin.iata, dest!.iata, month))

  return (
    <>
      <div className="filters">
        <AirportPicker label="To" value={dest} onChange={setDest} placeholder="e.g. Barcelona, LIS" />
        <label>Month
          <select value={month} onChange={e => setMonth(e.target.value)} aria-label="Month">
            {months().map(m => <option key={m} value={m}>{monthName(m)}</option>)}
          </select>
        </label>
        {dest && <button type="button" onClick={() => { const o = origin; setOrigin(dest); setDest(o) }} title="Swap direction">⇄ swap</button>}
      </div>
      {!dest && <p className="muted">Pick where you want to fly – or click a destination on the map in "Where from here".</p>}
      {error && <p className="error">{error}</p>}
      {loading && <p className="muted">Checking prices for {monthName(month)}…</p>}
      {data && dest && (
        <>
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}
          <Calendar title={`🛫 ${place(origin)} → ${place(dest)}`} month={month} fares={data.outbound} stats={data.outboundStats} />
          <Calendar title={`🛬 ${place(dest)} → ${place(origin)}`} month={month} fares={data.inbound} stats={data.inboundStats} />
        </>
      )}
    </>
  )
}

function Calendar({ title, month, fares, stats }: { title: string; month: string; fares: Fare[]; stats: Stats | null }) {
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
      <h2>{title}</h2>
      {stats
        ? <p className="small stats">Cheapest <b className="great-text">{pln(stats.min)}</b> · typically <b>{pln(stats.median)}</b> (usually {pln(stats.p25)}–{pln(stats.p75)}) · most expensive {pln(stats.max)} <span className="muted">– from {stats.count} prices this month</span></p>
        : <p className="muted">No direct Ryanair or Wizz Air flights this month.</p>}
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
          <ul className="fares">{byDay.get(picked)!.map(f => <FareRow key={f.airline + f.from.iata + f.departure} f={f} showPlace={false} />)}</ul>
        </>
      )}
    </section>
  )
}
