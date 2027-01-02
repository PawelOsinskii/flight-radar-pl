import { useCallback, useEffect, useMemo, useRef, useState } from 'react'
import { AirportPicker, originText } from './AirportPicker'
import { api } from './api'
import { HOME, mainAirport } from './home'
import { agrees, type Side } from './Places'
import { setToday } from './format'
import { DayView } from './DayView'
import { Back, Calendar, Chart, Globe, SoccerBall, Star, Suitcase } from './icons'
import { MatchView } from './MatchView'
import { RoutesView } from './RoutesView'
import { RouteView } from './RouteView'
import { readShared, SearchContext, type Shared } from './share'
import { useWatches, watches } from './watch'
import { cheaperCount, checkAll, WatchedView } from './Watched'
import { TripView } from './TripView'
import type { Airport, Origin } from './types'
import { lang, pl, setLang, t } from './i18n'
import { countPage, countTab } from './visits'

type Tab = 'routes' | 'day' | 'trip' | 'route' | 'match' | 'watch'
const TABS: { id: Tab; icon: React.ReactNode; title: string; text: string }[] = [
  { id: 'match', icon: <SoccerBall size={22} />, title: t('Fly to a match', 'Doleć na mecz'), text: t('Land before kickoff', 'Wyląduj przed meczem') },
  { id: 'routes', icon: <Globe size={20} />, title: t('Explore', 'Odkrywaj'), text: t('Where can I fly, direct or with changes?', 'Dokąd polecę, także z przesiadką?') },
  { id: 'day', icon: <Calendar size={20} />, title: t('Flights on a day', 'Loty w wybrany dzień'), text: t('Every flight on a date', 'Wszystkie loty danego dnia') },
  { id: 'trip', icon: <Suitcase size={20} />, title: t('Weekend & trip', 'Weekend i wyjazd'), text: t('There and back, any dates', 'Tam i z powrotem, dowolne daty') },
  { id: 'route', icon: <Chart size={20} />, title: t('Route prices', 'Ceny trasy'), text: t('A month of prices', 'Ceny na cały miesiąc') },
  { id: 'watch', icon: <Star size={20} />, title: t('Watched', 'Obserwowane'), text: t('Prices you follow', 'Ceny, które śledzisz') },
]

const saved = (): { code: string; only: boolean } => {
  try { return JSON.parse(localStorage.getItem('origin2') ?? '') } catch { return { code: localStorage.getItem('origin') ?? HOME.airport, only: false } }
}

document.title = t('Fly to Match – cheap flights to a match, for a weekend, anywhere', 'Doleć na mecz – tanie loty na mecz, na weekend i dokąd chcesz')
document.documentElement.lang = lang

/** The tab open before the language was switched (the switch reloads the page), otherwise the first one. */
function keptTab(): Tab {
  try { const k = sessionStorage.getItem('keep-tab') as Tab | null; return TABS.some(x => x.id === k) ? k! : 'match' } catch { return 'match' }
}

export default function App() {
  const [origin, setOriginState] = useState<Origin | null>(null)
  const [cityAirports, setCityAirports] = useState<Airport[]>([])
  const [dest, setDest] = useState<Airport | null>(null)
  const [tab, setTab] = useState<Tab>(keptTab)
  const [error, setError] = useState('')
  const [ready, setReady] = useState(false)
  const [demo, setDemo] = useState(false)

  const load = useCallback((code: string, only: boolean) =>
    api.airport(code).then(i => { setOriginState({ airport: i.airport, only }); setCityAirports(i.cityAirports) }), [])

  const setOrigin = useCallback((o: Origin) => {
    setOriginState(o)
    localStorage.setItem('origin2', JSON.stringify({ code: o.airport.iata, only: o.only }))
    api.airport(o.airport.iata).then(i => setCityAirports(i.cityAirports)).catch(() => setCityAirports([o.airport]))
  }, [])

  // one departure for the whole site: the match tab and the other tabs follow each other, so "from the United Kingdom" never turns into Warsaw
  const [chosen, setChosen] = useState<{ origin: Origin; keep: boolean } | null>(null)
  const [wholeCountry, setWholeCountry] = useState(false)
  const originNow = useRef<Origin | null>(null)
  originNow.current = origin
  const follow = useCallback((s: Side, keep: boolean) => {
    setChosen(null); setWholeCountry(s.kind === 'country')
    if (s.kind === 'same' || (originNow.current && agrees(s, originNow.current.airport))) return
    if (s.kind === 'city') { if (keep) setOrigin({ airport: s.airport, only: s.only }); else load(s.airport.iata, s.only).catch(() => {}); return }
    const code = mainAirport(s.cc)
    const find = code ? Promise.resolve(code) : api.listed().then(l => l.find(a => a.country === s.cc)?.iata ?? null)
    find.then(async c => { if (!c) return; await load(c, false); if (keep) localStorage.setItem('origin2', JSON.stringify({ code: c, only: false })) }).catch(() => {})
  }, [load, setOrigin])

  // a shared search (#/tab?...): its airport, tab and settings; the address keeps the search, so a reload or a bookmark opens it again
  const [shared, setShared] = useState<Shared | null>(null)
  const [home, setHome] = useState(0)
  const show = useCallback((sh: Shared) => {
    setShared(sh)
    if (sh.tab === 'route') setDest(sh.to)
    setTab(sh.tab); setVisited(v => (v.includes(sh.tab) ? v : [...v, sh.tab]))
  }, [])
  useEffect(() => {
    try { sessionStorage.removeItem('keep-tab') } catch { /* ignore */ }
    const health = api.health().then(h => { setToday(h.today); setDemo(h.demo) }).catch(() => {})
    const link = readShared(location.hash).catch(() => ({ shared: null, from: undefined }))
    link.then(({ from, shared: sh }) => {
      if (location.hash && !sh) history.replaceState(null, '', location.pathname + location.search)
      const s = from ?? saved()
      if (from && sh && sh.tab !== 'match') api.airport(from.code).then(i => setChosen({ origin: { airport: i.airport, only: from.only }, keep: false })).catch(() => {})
      load(s.code, s.only).catch(() => load('WAW', false)).catch(e => setError(e.message))
      if (sh) show(sh)
    })
    Promise.all([health, link]).finally(() => setReady(true))
    // another search put into the address of the open page
    const changed = () => {
      readShared(location.hash).then(({ from, shared: sh }) => {
        if (!sh) return
        if (from) load(from.code, from.only).catch(() => {})
        setHome(h => h + 1); setCameFrom(null); show(sh)
      }).catch(() => {})
    }
    window.addEventListener('hashchange', changed)
    return () => window.removeEventListener('hashchange', changed)
  }, [load, show])
  // watched prices: checked when the page opens and every 3 hours while it stays open (quietly – errors show in the Watched tab)
  const watched = useWatches()
  const cheaper = cheaperCount(watched)
  useEffect(() => {
    if (!ready) return
    const tick = () => { if (watches.all().length > 0 && watches.due()) checkAll().catch(() => {}) }
    tick()
    const t = setInterval(tick, 15 * 60_000)
    return () => clearInterval(t)
  }, [ready])
  const initial = <T extends Shared['tab']>(t: T) => (shared?.tab === t ? shared as Extract<Shared, { tab: T }> : undefined)

  // "← Back": from Route prices to the view the destination was picked in, with its filters and scroll position
  const [cameFrom, setCameFrom] = useState<Tab | null>(null)
  const [visited, setVisited] = useState<Tab[]>([tab])
  const scrolls = useRef<Partial<Record<Tab, number>>>({})
  const open = useCallback((t: Tab) => { if (location.hash) history.replaceState(null, '', location.pathname + location.search); setTab(t); setVisited(v => (v.includes(t) ? v : [...v, t])) }, [])
  // a search on the open tab writes itself into the address; the request for support waits for one too
  const [searched, setSearched] = useState<string[]>(['routes', 'day'])
  const search = useMemo(() => ({ active: tab as string, made: (t: string) => setSearched(l => (l.includes(t) ? l : [...l, t])) }), [tab])
  // on a phone the tabs scroll sideways: the open one is brought into view
  const tabs = useRef<HTMLElement>(null)
  useEffect(() => {
    const el = tabs.current?.querySelector<HTMLElement>('[aria-selected="true"]')
    if (el && tabs.current) tabs.current.scrollLeft = el.offsetLeft - (tabs.current.clientWidth - el.offsetWidth) / 2
  }, [tab, ready])
  // the visit counter: once when the page is ready, then each tab looked at
  const counted = useRef(false)
  useEffect(() => {
    if (!ready) return
    if (!counted.current) { counted.current = true; countPage(tab) } else countTab(tab)
  }, [ready, tab])
  const tabRef = useRef(tab)
  tabRef.current = tab
  const showPrices = useCallback((to: Airport) => {
    scrolls.current[tabRef.current] = window.scrollY
    setCameFrom(tabRef.current)
    setShared(null); setDest(to); open('route'); window.scrollTo({ top: 0, behavior: 'smooth' })
  }, [open])
  const back = () => {
    if (!cameFrom) return
    open(cameFrom); setCameFrom(null)
    const y = scrolls.current[cameFrom] ?? 0
    requestAnimationFrame(() => window.scrollTo({ top: y }))
  }
  // the name in the header: a fresh page of matches, whatever was open
  const goHome = () => { setShared(null); setCameFrom(null); setHome(h => h + 1); open('match'); window.scrollTo({ top: 0 }) }
  const cameFromTitle = TABS.find(t => t.id === cameFrom)?.title
  const airports = origin?.only ? [origin.airport] : cityAirports

  return (
    <SearchContext.Provider value={search}>
    <div className="page">
      <header className={`hero ${tab === 'match' ? 'pitch' : ''}`}>
        <div className="hero-inner">
          <a className="brand" href={pl ? '/pl/' : '/'} aria-label={t('Fly to Match – home page', 'Doleć na mecz – strona główna')}
            onClick={e => { if (e.ctrlKey || e.metaKey || e.shiftKey) return; e.preventDefault(); goHome() }}>
            <img className="logo" src="/logo.svg" alt="" width={52} height={52} />
            <div>
              <h1>{t('Fly to Match', 'Doleć na mecz')}</h1>
              <p>{t('Cheap flights to a match, for a weekend, anywhere', 'Tanie loty na mecz, na weekend i dokąd chcesz')}</p>
            </div>
          </a>
          <div className="lang" role="group" aria-label={t('Language', 'Język')}>
            <button type="button" aria-pressed={lang === 'en'} onClick={() => lang !== 'en' && setLang('en', tab)} lang="en">EN</button>
            <button type="button" aria-pressed={lang === 'pl'} onClick={() => lang !== 'pl' && setLang('pl', tab)} lang="pl">PL</button>
          </div>
          {/* a match has its own "Flying from" (a country or a few cities) – one such field at a time */}
          {tab !== 'match' && <div className="origin">
            <AirportPicker label={t('Flying from', 'Wylot z')} value={origin} text={originText(origin, cityAirports)} onChange={o => { setOrigin(o); setChosen({ origin: o, keep: true }) }} />
            {airports.length > 1 && <small>{t('Includes', 'Obejmuje')}: {airports.map(a => `${a.name} (${a.iata})`).join(' + ')}</small>}
            {wholeCountry && searched.includes('match') && <small>{t('One city at a time here – only matches are searched from the whole country.', 'Tu szukasz z jednego miasta – z całego kraju szukamy tylko lotów na mecz.')}</small>}
          </div>}
          <nav ref={tabs} className="modes" role="tablist" aria-label={t('What to search', 'Czego szukasz')}>
            {TABS.map(m => (
              <button key={m.id} type="button" role="tab" aria-selected={tab === m.id} className="mode" onClick={() => { open(m.id); setCameFrom(null); setShared(null) }}>
                {m.icon}
                <span><b>{m.title}{m.id === 'watch' && watched.length > 0 && <i className="count" title={t(`${cheaper} cheaper than when added`, `${cheaper} taniej niż przy dodaniu`)}>{cheaper > 0 ? `↓${cheaper}` : watched.length}</i>}</b><small>{m.text}</small></span>
              </button>
            ))}
          </nav>
        </div>
      </header>
      <main className="content">
        {error && <p className="error">{error}</p>}
        {demo && <p className="note">{t('Demo mode: saved prices for January 2027 (most data from Warsaw: 16 Jan, the weekend of 15–18 Jan, the Barcelona and Lisbon routes; Fly to a match: Inter – Juventus on 10 Jan).', 'Tryb pokazowy: zapisane ceny ze stycznia 2027 (najwięcej danych z Warszawy: 16 stycznia, weekend 15–18 stycznia, trasy do Barcelony i Lizbony; Doleć na mecz: Inter – Juventus 10 stycznia).')}</p>}
        {origin && ready && (
          <>
            {/* views stay in the page once opened (hidden), so going back keeps their filters and results */}
            {visited.includes('routes') && <div className="view" hidden={tab !== 'routes'}><RoutesView key={home} origin={origin} onPrices={showPrices} initial={initial('routes')} /></div>}
            {visited.includes('day') && <div className="view" hidden={tab !== 'day'}><DayView key={home} origin={origin} onPrices={showPrices} initial={initial('day')} /></div>}
            {visited.includes('trip') && <div className="view" hidden={tab !== 'trip'}><TripView key={home} origin={origin} onPrices={showPrices} initial={initial('trip')} /></div>}
            {visited.includes('match') && <div className="view" hidden={tab !== 'match'}><MatchView key={home} origin={origin} chosen={chosen} onFrom={follow} initial={initial('match')?.match} /></div>}
            {tab === 'watch' && <div className="view"><WatchedView onMatches={() => open('match')} /></div>}
            {tab === 'route' && (
              <div className="view">
                {cameFrom && <button type="button" className="btn back" onClick={back}><Back size={16} /> {t('Back to', 'Wróć do')} {cameFromTitle}</button>}
                <RouteView key={home} origin={origin} dest={dest} setDest={setDest} setOrigin={setOrigin} initialMonth={initial('route')?.month} />
              </div>
            )}
          </>
        )}
      </main>
      <footer>
        {searched.includes(tab) && <p className="support">
          {t('This site is free. If it helped you get to a match, you can support it:', 'Strona jest darmowa. Jeśli pomogła Ci dolecieć na mecz, możesz ją wesprzeć:')}{' '}
          <a className="coffee" href="https://buycoffee.to/flytomatch" target="_blank" rel="noopener">☕ {t('Buy me a coffee', 'Postaw mi kawę')}</a>
        </p>}
        {t("Prices from ryanair.com and wizzair.com, checked at the time shown with each flight; other airlines from recent Aviasales searches (Travelpayouts) – you always book on the airline's site. Price ratings come from the history of prices seen here.", 'Ceny z ryanair.com i wizzair.com, sprawdzone o czasie podanym przy locie; inne linie z ostatnich wyszukiwań na Aviasales (Travelpayouts) – zawsze rezerwujesz na stronie linii. Oceny cen pochodzą z historii cen widzianych tutaj.')}
        {' · '}<a href={t('/en/matches', '/pl/mecze')}>{t('How to fly to a match: clubs', 'Jak dolecieć na mecz: kluby')}</a>
        {' · '}<a href={t('/en/about', '/pl/informacje')}>{t('About and privacy', 'Informacje i prywatność')}</a>
        {' · '}<a href={'mailto:' + ['kontakt', 'dolecnamecz.pl'].join('@')}>{t('Contact', 'Kontakt')}</a>
        {' · '}<a href="https://github.com/PawelOsinskii/flight-radar-pl">{t('Source on GitHub', 'Kod na GitHubie')}</a>
      </footer>
    </div>
    </SearchContext.Provider>
  )
}
