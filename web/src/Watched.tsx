import { useState } from 'react'
import { api } from './api'
import { DealBadge, linkLabel, siteOf } from './FareRow'
import { ago, isoDate, pln, today } from './format'
import { External, Star } from './icons'
import { LegRow, Pass } from './Pass'
import type { Fare } from './types'
import { legKey, lowest, titleOf, watches, watchId, legOf, useWatches, type LegNow, type Watch } from './watch'
import { pl, t } from './i18n'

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
export function WatchStar({ fares, title, small }: { fares: Fare[]; title: string; small?: boolean }) {
  useWatches()
  const [error, setError] = useState('')
  const id = watchId(fares.map(legOf))
  const on = watches.has(id)
  return (
    <>
      <button type="button" className={small ? 'link-btn watch' : 'btn watch'} aria-pressed={on}
        onClick={() => { if (on) watches.remove(id); else setError(watches.add(title, fares) ?? '') }}>
        <Star size={15} /> {on ? t('Watching', 'Obserwujesz') : t('Watch price', 'Obserwuj cenę')}
      </button>
      {error && <small className="error">{error}</small>}
    </>
  )
}

/** The watched list: today's price against the price when added, the lowest seen and a small history line. */
export function WatchedView({ onMatches }: { onMatches: () => void }) {
  const list = useWatches()
  const [busy, setBusy] = useState(false)
  const [error, setError] = useState('')
  const checked = list.map(w => w.checkedAt).filter(Boolean).sort().at(0)
  const sorted = [...list].sort((a, b) => a.legs[0].departure.localeCompare(b.legs[0].departure))
  const check = () => { setBusy(true); setError(''); checkAll().catch(e => setError(e.message)).finally(() => setBusy(false)) }

  if (list.length === 0) return (
    <section className="card">
      <h2 className="with-icon"><Star /> {t('No watched flights yet', 'Nie obserwujesz jeszcze lotów')}</h2>
      <p className="muted">{pl
        ? <>Kliknij <b>☆ Obserwuj cenę</b> przy dowolnym locie lub wyjeździe – w zakładkach Doleć na mecz, Weekend i wyjazd, Loty w wybrany dzień albo Ceny trasy. Cena jest sprawdzana co kilka godzin, gdy ta strona jest otwarta, a tutaj widzisz, czy potaniało.</>
        : <>Press <b>☆ Watch price</b> on any flight or trip – in Fly to a match, Weekend & trip, Flights on a day or Route prices. Its price is checked again every few hours while this page is open, and you see here whether it got cheaper.</>}</p>
      <p><button type="button" className="btn primary" onClick={onMatches}>{t('Find a flight to a match', 'Znajdź lot na mecz')}</button></p>
      <p className="small muted">{t('The list is kept only in this browser – no account, nothing sent anywhere except the flights to price.', 'Lista jest zapisana tylko w tej przeglądarce – bez konta, nic nie jest wysyłane poza lotami do wyceny.')}</p>
    </section>
  )
  return (
    <>
      <div className="search-row">
        <p className="summary"><b>{list.length}</b> {t('watched', 'obserwowanych')} · {checked ? `${t('prices checked', 'ceny sprawdzone')} ${ago(checked)}` : t('not checked yet', 'jeszcze nie sprawdzone')}</p>
        <button type="button" className="btn primary" onClick={check} disabled={busy}>{busy ? t('Checking…', 'Sprawdzam…') : t('Check prices now', 'Sprawdź ceny teraz')}</button>
        <p className="small muted">{t('Kept only in this browser. Checked again every 3 hours while the page is open; flown trips drop off.', 'Zapisane tylko w tej przeglądarce. Sprawdzane co 3 godziny, gdy strona jest otwarta; odbyte loty znikają.')}</p>
      </div>
      {error && <p className="error">{error}</p>}
      <ul className="cards" aria-label={t('Watched flights', 'Obserwowane loty')}>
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
    <Pass tone={tone} label={titleOf(w)}
      main={<>
        <div className="pass-head"><b>{titleOf(w)}</b><span className="muted">{t('added', 'dodano')} {ago(w.addedAt)} {t('at', 'za')} {pln(w.addedPln)}</span></div>
        <div className="pass-legs">
          {fares.map((f, i) => <LegRow key={i} k={w.legs.length === 1 ? t('Flight', 'Lot') : i === 0 ? t('Out', 'Tam') : i === w.legs.length - 1 ? t('Back', 'Powrót') : t('Then', 'Potem')} f={f}
            price={w.legs.length > 1 && w.now?.[i]?.fare?.pln != null ? pln(w.now[i].fare!.pln) : undefined} />)}
        </div>
        {w.now?.map((n, i) => n.state === 'gone'
          ? <p key={i} className="small note">{t(`No ${w.fares[i].airlineName} flight ${w.legs[i].from} → ${w.legs[i].to} that day any more – sold out or cancelled.`, `Nie ma już lotu ${w.fares[i].airlineName} ${w.legs[i].from} → ${w.legs[i].to} tego dnia – wyprzedany albo odwołany.`)}</p>
          : n.state === 'past' ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to} {t('has been flown.', '– lot już się odbył.')}</p>
          : n.stale ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to}: {t("couldn't check it this time – the last known price is shown.", 'tym razem nie udało się sprawdzić – pokazana jest ostatnia znana cena.')}</p>
          : !n.exact ? <p key={i} className="small muted">{w.legs[i].from} → {w.legs[i].to}: {t("the airline's cheapest price that day – this exact flight isn't priced on its own.", 'najtańsza cena linii tego dnia – ten konkretny lot nie ma osobnej ceny.')}</p>
          : null)}
        {w.history.length > 1 && <Sparkline w={w} />}
      </>}
      stub={<>
        <small className="stub-k">{w.legs.length > 1 ? t('Total now', 'Razem teraz') : t('Price now', 'Cena teraz')}</small>
        <b className="price-big">{price == null ? '–' : pln(price)}</b>
        {diff != null && diff !== 0 && <span className={`deal ${diff < 0 ? 'great' : 'expensive'}`}>{diff < 0 ? '↓' : '↑'} {pln(Math.abs(diff))} {diff < 0 ? t('cheaper than when added', 'taniej niż przy dodaniu') : t('dearer than when added', 'drożej niż przy dodaniu')}</span>}
        {diff === 0 && w.checkedAt && <span className="deal typical">{t('Same as when added', 'Tak samo jak przy dodaniu')}</span>}
        {w.history.length > 1 && <small className="muted">{t('Lowest seen', 'Najniższa widziana')} {pln(low)}</small>}
        {w.legs.length === 1 && w.now?.[0]?.fare && <DealBadge rating={w.now[0].fare.rating} />}
        {fares.map((f, i) => (
          <a key={i} className="btn primary" href={f.link} target="_blank" rel="noreferrer">
            {w.legs.length > 1 ? `${f.from.iata}→${f.to.iata}: ` : ''}{w.legs.length > 1 ? siteOf(f) : linkLabel(f)} <External size={15} />
          </a>
        ))}
        <button type="button" className="btn" onClick={() => watches.remove(w.id)}>{t('Stop watching', 'Przestań obserwować')}</button>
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
    <figure className="spark" aria-label={`${t('Price history', 'Historia ceny')}: ${pts.map(p => pln(p.pln)).join(', ')}`}>
      <svg viewBox={`0 0 ${W} ${H}`} width={W} height={H} role="img" aria-hidden="true">
        <path d={d} fill="none" stroke="currentColor" strokeWidth={2} strokeLinejoin="round" strokeLinecap="round" />
        <circle cx={x(pts.length - 1)} cy={y(pts[pts.length - 1].pln)} r={4} fill="currentColor" stroke="var(--surface)" strokeWidth={2} />
      </svg>
      <figcaption className="small muted">{pln(pts[0].pln)} → {pln(pts[pts.length - 1].pln)} · {t(`${pts.length} checks`, `sprawdzeń: ${pts.length}`)}</figcaption>
    </figure>
  )
}
