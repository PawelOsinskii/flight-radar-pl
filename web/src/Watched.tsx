import { useState } from 'react'
import { api } from './api'
import { DealBadge, linkLabel } from './FareRow'
import { ago, isoDate, pln, today } from './format'
import { External, Star } from './icons'
import { LegRow, Pass } from './Pass'
import type { Fare } from './types'
import { legKey, lowest, watches, watchId, legOf, useWatches, type LegNow, type Watch } from './watch'

const BATCH = 60
let running: Promise<void> | null = null

/** Asks the server for today's prices of every watched flight (each leg once) and saves the answers. */
export function checkAll(): Promise<void> {
  running ??= (async () => {
    const todayIso = isoDate(today())
    const legs = new Map(watches.all().flatMap(w => w.legs).filter(l => l.departure.slice(0, 10) >= todayIso).map(l => [legKey(l), l]))
    const all = [...legs.values()]
    const answers = new Map<string, LegNow>()
    for (let i = 0; i < all.length; i += BATCH) {
      const part = all.slice(i, i + BATCH)
      const r = await api.watch(part)
      r.prices.forEach((p, j) => answers.set(legKey(part[j]), p))
    }
    // a flown leg isn't asked about – it's "past"
    for (const w of watches.all()) for (const l of w.legs) if (!answers.has(legKey(l))) answers.set(legKey(l), { state: 'past', exact: false, fare: null })
    watches.update(answers, todayIso)
  })().finally(() => { running = null })
  return running
}

/** How many watched trips are cheaper now than when they were added. */
export const cheaperCount = (list: Watch[]) => list.filter(w => { const p = watches.price(w); return p != null && p < w.addedPln - 0.5 }).length

/** "☆ Watch price" – adds the flights (one, or the legs of a trip) to the watched list; pressed again removes them. */
export function WatchStar({ fares, title }: { fares: Fare[]; title: string }) {
  useWatches()
  const [error, setError] = useState('')
  const id = watchId(fares.map(legOf))
  const on = watches.has(id)
  return (
    <>
      <button type="button" className="btn watch" aria-pressed={on}
        onClick={() => { if (on) watches.remove(id); else setError(watches.add(title, fares) ?? '') }}>
        <Star size={15} /> {on ? 'Watching' : 'Watch price'}
      </button>
      {error && <small className="error">{error}</small>}
    </>
  )
}

/** The watched list: today's price against the price when added, the lowest seen and a small history line. */
export function WatchedView() {
  const list = useWatches()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const checked = list.map(w => w.checkedAt).filter(Boolean).sort().at(0)
  const sorted = [...list].sort((a, b) => a.legs[0].departure.localeCompare(b.legs[0].departure))
  const check = () => { setBusy(true); setError(''); checkAll().catch(e => setError(e.message)).finally(() => setBusy(false)) }

  if (list.length === 0) return (
    <section className="card">
      <h2 className="with-icon"><Star /> No watched flights yet</h2>
      <p className="muted">Press <b>☆ Watch price</b> on any flight or trip – in One day, Trip, Route prices or Fly to a match.
        Its price is checked again every few hours while this page is open, and you see here whether it got cheaper.</p>
      <p className="small muted">The list is kept only in this browser – no account, nothing sent anywhere except the flights to price.</p>
    </section>
  )
  return (
    <>
      <div className="search-row">
        <p className="summary"><b>{list.length}</b> watched · {checked ? `prices checked ${ago(checked)}` : 'not checked yet'}</p>
        <button type="button" className="btn primary" onClick={check} disabled={busy}>{busy ? 'Checking…' : 'Check prices now'}</button>
        <p className="small muted">Kept only in this browser. Checked again every 3 hours while the page is open; flown trips drop off.</p>
      </div>
      {error && <p className="error">{error}</p>}
      <ul className="cards" aria-label="Watched flights">
        {sorted.map(w => <WatchCard key={w.id} w={w} />)}
      </ul>
    </>
  )
}

function WatchCard({ w }: { w: Watch }) {
  const price = watches.price(w)
  const diff = price == null ? null : Math.round(price - w.addedPln)
  const tone = diff == null ? 'expensive' : diff < 0 ? 'great' : diff > 0 ? 'expensive' : 'typical'
  const fares = w.legs.map((_, i) => w.now?.[i]?.fare ?? w.fares[i])
  const low = lowest(w)
  return (
    <Pass tone={tone} label={w.title}
      main={<>
        <div className="pass-head"><b>{w.title}</b><span className="muted">added {ago(w.addedAt)} at {pln(w.addedPln)}</span></div>
        <div className="pass-legs">
          {fares.map((f, i) => <LegRow key={i} k={w.legs.length === 1 ? 'Flight' : i === 0 ? 'Out' : i === w.legs.length - 1 ? 'Back' : 'Then'} f={f}
            price={w.legs.length > 1 && w.now?.[i]?.fare?.pln != null ? pln(w.now[i].fare!.pln) : undefined} />)}
        </div>
        {w.now?.map((n, i) => n.state === 'gone'
          ? <p key={i} className="small note">No {w.fares[i].airlineName} flight {w.legs[i].from} → {w.legs[i].to} that day any more – sold out or cancelled.</p>
          : n.state === 'past' ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to} has been flown.</p>
          : n.stale ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to}: couldn't check it this time – the last known price is shown.</p>
          : !n.exact ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to}: the airline's cheapest price that day – this exact flight isn't priced on its own.</p>
          : null)}
        {w.history.length > 1 && <Sparkline w={w} />}
      </>}
      stub={<>
        <small className="stub-k">{w.legs.length > 1 ? 'Total now' : 'Price now'}</small>
        <b className="price-big">{price == null ? '–' : pln(price)}</b>
        {diff != null && diff !== 0 && <span className={`deal ${diff < 0 ? 'great' : 'expensive'}`}>{diff < 0 ? '↓' : '↑'} {pln(Math.abs(diff))} {diff < 0 ? 'cheaper' : 'dearer'} than when added</span>}
        {diff === 0 && w.checkedAt && <span className="deal typical">Same as when added</span>}
        {w.history.length > 1 && <small className="muted">Lowest seen {pln(low)}</small>}
        {w.legs.length === 1 && w.now?.[0]?.fare && <DealBadge price={w.now[0].fare.pln} rating={w.now[0].fare.rating} />}
        {fares.map((f, i) => (
          <a key={i} className="btn primary" href={f.link} target="_blank" rel="noreferrer">
            {w.legs.length > 1 ? `${f.from.iata}→${f.to.iata}: ` : ''}{w.legs.length > 1 ? linkLabel(f).replace('Book on ', '').replace('Check on ', '') : linkLabel(f)} <External size={15} />
          </a>
        ))}
        <button type="button" className="btn" onClick={() => watches.remove(w.id)}>Stop watching</button>
      </>} />
  )
}

/** The price since it was added – one thin line, the first and the last price labelled. */
function Sparkline({ w }: { w: Watch }) {
  const pts = w.history
  const W = 220, H = 44, P = 4
  const lo = Math.min(...pts.map(p => p.pln)), hi = Math.max(...pts.map(p => p.pln))
  const x = (i: number) => P + (i * (W - 2 * P)) / (pts.length - 1)
  const y = (v: number) => (hi === lo ? H / 2 : P + ((hi - v) * (H - 2 * P)) / (hi - lo))
  const d = pts.map((p, i) => `${i ? 'L' : 'M'}${x(i).toFixed(1)},${y(p.pln).toFixed(1)}`).join('')
  return (
    <figure className="spark" aria-label={`Price history: ${pts.map(p => pln(p.pln)).join(', ')}`}>
      <svg viewBox={`0 0 ${W} ${H}`} width={W} height={H} role="img" aria-hidden="true">
        <path d={d} fill="none" stroke="currentColor" strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />
        <circle cx={x(pts.length - 1)} cy={y(pts[pts.length - 1].pln)} r={4} fill="currentColor" stroke="var(--surface)" strokeWidth={2} />
      </svg>
      <figcaption className="small muted">{pln(pts[0].pln)} → {pln(pts[pts.length - 1].pln)} · {pts.length} checks</figcaption>
    </figure>
  )
}
