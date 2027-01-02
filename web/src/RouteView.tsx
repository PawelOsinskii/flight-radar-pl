import { useEffect, useMemo, useRef, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { day, longDay, monthName, months, monthVerdict, openingMonth, place, pln, shortTrip, sum } from './format'
import { Airline, FareLine, linkLabel, siteOf, Times } from './FareRow'
import { Arrow, Back, Calendar as CalIcon, External, Landing, Plane, Swap, TakeOff } from './icons'
import type { Airport, Fare, Origin, Stats } from './types'
import { usePolling } from './usePolling'
import { ShareButton, shareUrl } from './share'
import { useStored } from './Filters'
import { pl, t } from './i18n'

/** A month-long price calendar for a route in both directions, each day rated against the typical price.
 *  The two calendars step through months on their own (out on the 31st, back early next month); a flight picked in each
 *  is kept while you browse and makes "your trip" – one return search when the airline sells both together. */
export function RouteView({ origin: from, dest, setDest, setOrigin, initialMonth }: {
  origin: Origin; dest: Airport | null; setDest: (a: Airport) => void; setOrigin: (o: Origin) => void; initialMonth?: string
}) {
  const origin = from.airport
  const [outMonth, setOutMonth] = useState(initialMonth || openingMonth())
  const [backMonth, setBackMonth] = useState(initialMonth || openingMonth())
  const [trip, setTrip] = useStored<'return' | 'oneway'>('route-trip', 'return')
  const oneWay = trip === 'oneway'
  const [out, setOut] = useState<Fare | null>(null)
  const [back, setBack] = useState<Fare | null>(null)
  const route = dest ? `${origin.iata}:${from.only}:${dest.iata}` : null
  const outQ = usePolling(route ? `${route}:${outMonth}` : null, () => api.month(from, dest!.iata, outMonth))
  const backQ = usePolling(route && !oneWay && backMonth !== outMonth ? `${route}:${backMonth}` : null, () => api.month(from, dest!.iata, backMonth))
  const backData = backMonth === outMonth ? outQ.data : backQ.data
  // another route: the picked flights belong to the old one
  useEffect(() => { setOut(null); setBack(null) }, [route])
  const both = (m: string) => { setOutMonth(m); setBackMonth(m) }
  const pickOut = (f: Fare | null) => {
    setOut(f)
    if (f && back && !after(f, back)) setBack(null)
    if (f && backMonth < f.departure.slice(0, 7)) setBackMonth(f.departure.slice(0, 7))
  }
  const data = outQ.data
  const short = !oneWay && data && outMonth === backMonth ? shortTrip(data.outbound.filter(f => f.departure.startsWith(outMonth)), data.inbound) : null
  const error = outQ.error || backQ.error

  return (
    <>
      <div className="search-row">
        <AirportPicker label={t('To', 'Dokąd')} value={dest ? { airport: dest, only: false } : null} onChange={o => setDest(o.airport)} placeholder={t('e.g. Barcelona, LIS', 'np. Barcelona, LIS')} cities={false} />
        <div className="field"><span><CalIcon size={16} /> {t('Month', 'Miesiąc')}</span>
          <MonthStepper month={outMonth} onMonth={both} />
        </div>
        <div className="field"><span>{t('Trip', 'Podróż')}</span>
          <div className="segmented" role="group" aria-label={t('Trip', 'Podróż')}>
            <button type="button" aria-pressed={!oneWay} onClick={() => setTrip('return')}>{t('There and back', 'Tam i z powrotem')}</button>
            <button type="button" aria-pressed={oneWay} onClick={() => setTrip('oneway')}>{t('One way', 'W jedną stronę')}</button>
          </div>
        </div>
        {dest && <button type="button" className="btn swap" onClick={() => { const o = origin; setOrigin({ airport: dest, only: false }); setDest(o) }} title={t('Swap direction', 'Zamień kierunek')}><Swap size={16} /> {t('swap', 'zamień')}</button>}
        {dest && <ShareButton title={`${origin.city} – ${dest.city}: ${t('prices', 'ceny')}`} url={() => shareUrl(from, { tab: 'route', to: dest, month: outMonth })} />}
      </div>
      {!dest && <p className="muted">{t('Pick where you want to fly – or click a destination in Explore.', 'Wybierz, dokąd chcesz lecieć – albo kliknij kierunek w zakładce Odkrywaj.')}</p>}
      {!dest && <Popular origin={from} month={outMonth} onPick={setDest} />}
      {error && <p className="error">{error}</p>}
      {outQ.loading && <p className="loading">{t('Checking prices for', 'Sprawdzam ceny:')} {monthName(outMonth)}…</p>}
      {data && dest && (
        <>
          {data.notes.filter(n => data.routeKnown || !(n.startsWith('No airline we check') || n.startsWith('Żadna ze sprawdzanych'))).map(n => <p key={n} className="note">⚠️ {n}</p>)}
          {data.routeKnown ? (
            <>
              {(out || (!oneWay && back)) && <YourTrip out={out} back={oneWay ? null : back} oneWay={oneWay} onClear={w => (w === 'out' ? setOut(null) : setBack(null))} />}
              {!out && (oneWay || !back) && <p className="small muted">{oneWay
                ? t('Tip: click a day and pick a flight – or use the booking link next to it.', 'Podpowiedź: kliknij dzień i wybierz lot – albo od razu użyj linku do rezerwacji obok niego.')
                : t('Tip: pick a flight there and a flight back – each calendar has its own month.', 'Podpowiedź: wybierz lot tam i lot powrotny – każdy kalendarz ma własny miesiąc.')}</p>}
              {short && !out && !back && <p className="short-trip">💡 {t('Cheapest for 2–4 days this month:', 'Najtaniej na 2–4 dni w tym miesiącu:')} <b>{day(short.out.departure)} – {day(short.back.departure)}, {pln(short.pln)}</b>
                <button type="button" className="btn" onClick={() => { setOut(short.out); setBack(short.back) }}>{t('Pick these flights', 'Wybierz te loty')}</button></p>}
              <p className="legend small" aria-label={t('Colours', 'Kolory')}><span className="muted">{t('Against the other days of the month:', 'Na tle innych dni miesiąca:')}</span>
                {([['great', t('great', 'świetna')], ['good', t('good', 'dobra')], ['typical', t('typical', 'typowa')], ['expensive', t('dear', 'droga')]] as const).map(([c, n]) => <span key={c}><i className={`cell-colour ${c}`} /> {n}</span>)}</p>
              <Calendar icon={<TakeOff />} title={`${ends(origin, data.outbound.map(f => f.from))} → ${ends(dest, data.outbound.map(f => f.to))}`} month={outMonth} fares={data.outbound} stats={data.outboundStats}
                next={data.nextOutbound} onMonth={setOutMonth} chosen={out} onChoose={pickOut} kind="out" oneWay={oneWay} />
              {oneWay ? null : backData
                ? <Calendar icon={<Landing />} title={`${ends(dest, backData.inbound.map(f => f.from))} → ${ends(origin, backData.inbound.map(f => f.to))}`} month={backMonth} fares={backData.inbound} stats={backData.inboundStats}
                    next={backData.nextInbound} onMonth={setBackMonth} chosen={back} onChoose={setBack} kind="back" after={out} />
                : <p className="loading">{t('Checking prices for', 'Sprawdzam ceny:')} {monthName(backMonth)}…</p>}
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

/** "Warsaw (WAW, WMI)" – the city with the airports these flights really use; without flights, the picked airport. */
const ends = (a: Airport, used: Airport[]) => {
  const codes = [...new Set(used.map(x => x.iata))].sort()
  return codes.length > 0 ? `${a.city || a.name} (${codes.join(', ')})` : place(a)
}

// the airports of cities most people fly to for a weekend
const LIKED = ['BCN', 'FCO', 'CIA', 'STN', 'LTN', 'LGW', 'CDG', 'BVA', 'BGY', 'MXP', 'LIS', 'OPO', 'ATH', 'AMS', 'EIN', 'MLA', 'AGP', 'MAD', 'VLC', 'NAP', 'CPH', 'BUD', 'PRG', 'VIE']

/** Nothing picked yet: three liked places with a direct flight and its cheapest price that month. */
function Popular({ origin, month, onPick }: { origin: Origin; month: string; onPick: (a: Airport) => void }) {
  const { data } = usePolling(`popular:${origin.airport.iata}:${origin.only}:${month}`, () => api.routes(origin, month))
  const priced = (data?.destinations ?? []).filter(d => d.fromPln != null).sort((a, b) => a.fromPln! - b.fromPln!)
  const liked = priced.filter(d => LIKED.includes(d.airport.iata))
  const three = [...liked, ...priced.filter(d => !liked.includes(d))].filter((d, i, l) => l.findIndex(x => x.airport.city === d.airport.city) === i).slice(0, 3)
  if (three.length === 0) return null
  return (
    <ul className="tiles" aria-label={t('Popular routes', 'Popularne trasy')}>
      {three.map(d => (
        <li key={d.airport.iata}><button type="button" className="tile" onClick={() => onPick(d.airport)}>
          <span className="tile-code" aria-hidden="true">{d.airport.iata}</span>
          <span className="tile-text"><b>{d.airport.city || d.airport.name}</b><span className="from-price">{t('from', 'od')} <b>{pln(d.fromPln)}</b> {t('one way', 'w jedną stronę')}</span></span>
          <Arrow size={18} />
        </button></li>
      ))}
    </ul>
  )
}

/** Does the return leave after the outbound lands? Both times are local at the destination, so they compare directly.
 *  The same day with no exact times (a day price with several departures) counts as fine. */
function after(out: Fare, back: Fare) {
  const od = out.departure.slice(0, 10), bd = back.departure.slice(0, 10)
  if (bd !== od) return bd > od
  if (out.times?.length || back.times?.length) return true
  return back.departure > (out.arrival ?? out.departure)
}

function YourTrip({ out, back, oneWay, onClear }: { out: Fare | null; back: Fare | null; oneWay: boolean; onClear: (w: 'out' | 'back') => void }) {
  const [link, setLink] = useState<string | null | undefined>(undefined)
  useEffect(() => {
    setLink(undefined)
    if (!out || !back) return
    let stop = false
    api.returnLink(out, back).then(r => { if (!stop) setLink(r.link) }).catch(() => { if (!stop) setLink(null) })
    return () => { stop = true }
  }, [out, back])
  const row = (f: Fare | null, w: 'out' | 'back') => (
    <li className="trip-pick">
      {w === 'out' ? <TakeOff size={16} /> : <Landing size={16} />}
      {f
        ? <span><b>{longDay(f.departure.slice(0, 10))}</b> · <Times f={f} /> · <Airline f={f} /> · <b>{pln(f.pln)}</b>
            {' '}<button type="button" className="link-btn" onClick={() => onClear(w)}>{t('remove', 'usuń')}</button></span>
        : <span className="muted">{w === 'out' ? t('Pick a flight there in the first calendar.', 'Wybierz lot tam w pierwszym kalendarzu.') : t('Pick a flight back in the second calendar.', 'Wybierz lot powrotny w drugim kalendarzu.')}</span>}
    </li>
  )
  const total = out?.pln != null && back?.pln != null ? sum(out.pln, back.pln) : null
  return (
    <section className="card your-trip" aria-label={t('Your trip', 'Twoja podróż')}>
      <h2>{oneWay ? t('Your flight', 'Twój lot') : t('Your trip', 'Twoja podróż')}{!oneWay && total != null && <> · <span className="price">{pln(total)}</span></>}</h2>
      <ul>{row(out, 'out')}{!oneWay && row(back, 'back')}</ul>
      {oneWay && out && <a className="btn primary" href={out.link} target="_blank" rel="noreferrer">{siteOf(out) === 'Google Flights' ? linkLabel(out) : t(`Book one way on ${siteOf(out)}`, `Rezerwuj w jedną stronę na ${siteOf(out)}`)} <External size={14} /></a>}
      {out && back && link === undefined && <p className="small muted">{t('Preparing the booking link…', 'Przygotowuję link do rezerwacji…')}</p>}
      {out && back && link && <a className="btn primary" href={link} target="_blank" rel="noreferrer">{t(`Book return on ${siteOf(out)}`, `Rezerwuj tam i z powrotem na ${siteOf(out)}`)} <External size={14} /></a>}
      {out && back && link === null && <p className="small muted">{t('Different airlines or airports – book each flight on its own:', 'Różne linie albo lotniska – zarezerwuj każdy lot osobno:')}{' '}
        <a href={out.link} target="_blank" rel="noreferrer">{t('there', 'tam')}: {linkLabel(out)}</a> · <a href={back.link} target="_blank" rel="noreferrer">{t('back', 'powrót')}: {linkLabel(back)}</a></p>}
    </section>
  )
}

function Calendar({ icon, title, month, fares, stats, next, onMonth, chosen, onChoose, kind, after: outFare, oneWay }: {
  icon: React.ReactNode; title: string; month: string; fares: Fare[]; stats: Stats | null; next: string | null; onMonth: (m: string) => void
  chosen: Fare | null; onChoose: (f: Fare | null) => void; kind: 'out' | 'back'; after?: Fare | null; oneWay?: boolean
}) {
  const [picked, setPicked] = useState<string | null>(null)
  const details = useRef<HTMLDivElement>(null)
  // the day's flights open under the calendar, often below the edge of the screen
  useEffect(() => { if (picked) details.current?.scrollIntoView({ block: 'nearest', behavior: 'smooth' }) }, [picked])
  const byDay = useMemo(() => {
    const m = new Map<string, Fare[]>()
    for (const f of fares) {
      const d = f.departure.slice(0, 10)
      m.set(d, [...(m.get(d) ?? []), f].sort((a, b) => (a.pln ?? 1e9) - (b.pln ?? 1e9)))
    }
    return m
  }, [fares])
  const verdict = useMemo(() => monthVerdict([...byDay.values()].flatMap(l => (l[0].pln == null ? [] : [l[0].pln]))), [byDay])
  const first = new Date(`${month}-01T12:00:00`)
  const days = new Date(first.getFullYear(), first.getMonth() + 1, 0).getDate()
  const lead = (first.getDay() + 6) % 7
  const cells = [...Array(lead).fill(null), ...Array.from({ length: days }, (_, i) => `${month}-${String(i + 1).padStart(2, '0')}`)]
  const tooEarly = (d: string) => kind === 'back' && !!outFare && d < outFare.departure.slice(0, 10)
  const same = (a: Fare, b: Fare | null) => !!b && a.airline === b.airline && a.from.iata === b.from.iata && a.departure === b.departure

  return (
    <section className="card">
      <div className="cal-head">
        <h2 className="with-icon">{icon} {title}</h2>
        <MonthStepper month={month} onMonth={m => { setPicked(null); onMonth(m) }} labels />
      </div>
      {stats
        ? <p className="small stats">{t('Cheapest', 'Najtaniej')} <b className="great-text">{pln(stats.min)}</b> · {t('typically', 'zwykle')} <b>{pln(stats.median)}</b> ({t('usually', 'przeważnie')} {pln(stats.p25)}–{pln(stats.p75)}) · {t('most expensive', 'najdrożej')} {pln(stats.max)} <span className="muted">– {t(`from ${stats.count} prices this month`, `z ${stats.count} cen w tym miesiącu`)}</span></p>
        : next
          ? <p className="next-flight">{t('No flights this month.', 'Brak lotów w tym miesiącu.')} <b>{t('Nearest flight:', 'Najbliższy lot:')} {longDay(next)} {next.slice(0, 4)}</b>
              {next.slice(0, 7) !== month && months().includes(next.slice(0, 7)) &&
                <button type="button" className="btn" onClick={() => onMonth(next.slice(0, 7))}>{t('Show', 'Pokaż')} {monthName(next.slice(0, 7))} <Arrow size={14} /></button>}</p>
          : <p className="muted">{t('No flights this month, and none found in the next 12 months.', 'Brak lotów w tym miesiącu i w kolejnych 12 miesiącach.')}</p>}
      {kind === 'back' && outFare && <p className="small muted">{t(`Days before your flight there (${day(outFare.departure)}) are greyed out.`, `Dni przed lotem tam (${day(outFare.departure)}) są wyszarzone.`)}</p>}
      <div className="calendar" role="grid" aria-label={title}>
        {(pl ? ['Pn', 'Wt', 'Śr', 'Cz', 'Pt', 'So', 'Nd'] : ['Mon', 'Tue', 'Wed', 'Thu', 'Fri', 'Sat', 'Sun']).map(d => <div key={d} className="dow">{d}</div>)}
        {cells.map((d, i) => {
          if (!d) return <div key={`x${i}`} />
          const list = byDay.get(d)
          const best = list?.[0]
          const early = tooEarly(d)
          const isChosen = chosen?.departure.slice(0, 10) === d
          return (
            <button key={d} type="button" role="gridcell" disabled={!best || early}
              className={`cell ${best && !early ? (best.pln == null ? 'typical' : verdict(best.pln).toLowerCase()) : 'none'} ${picked === d ? 'picked' : ''} ${isChosen ? 'chosen' : ''}`}
              onClick={() => setPicked(picked === d ? null : d)} aria-label={`${longDay(d)}${best ? `, ${t('from', 'od')} ${pln(best.pln)}` : `, ${t('no flights', 'brak lotów')}`}${isChosen ? `, ${t('picked', 'wybrany')}` : ''}`}>
              <span className="n">{Number(d.slice(8))}{isChosen && ' ✓'}</span>
              {best && <b>{pln(best.pln)}</b>}
              {list && <span className="dots">{[...new Set(list.map(f => f.color))].map(c => <i key={c} style={{ background: c }} />)}</span>}
            </button>
          )
        })}
      </div>
      {picked && byDay.get(picked) && (
        <div ref={details} className="day-flights">
          <h3>{longDay(picked)}</h3>
          <ul className="fare-lines">{byDay.get(picked)!.map(f => (
            <FareLine key={f.airline + f.from.iata + f.departure} f={f} verdict={f.pln == null ? undefined : verdict(f.pln)}
              pick={same(f, chosen)
                ? <button type="button" className="btn chosen-btn" aria-pressed="true" onClick={() => onChoose(null)}>✓ {kind === 'out' ? (oneWay ? t('Your flight', 'Twój lot') : t('Your flight there', 'Twój lot tam')) : t('Your flight back', 'Twój lot powrotny')}</button>
                : <button type="button" className="btn" aria-pressed="false" onClick={() => { onChoose(f); setPicked(null) }}>{kind === 'out' ? (oneWay ? t('Pick this flight', 'Wybierz ten lot') : t('Pick as flight there', 'Wybierz jako lot tam')) : t('Pick as flight back', 'Wybierz jako lot powrotny')}</button>} />
          ))}</ul>
        </div>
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
