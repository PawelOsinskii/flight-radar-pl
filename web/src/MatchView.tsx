import { useEffect, useMemo, useRef, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { HOME } from './home'
import { Airline, CompareLinks, linkLabel, placeText } from './FareRow'
import { country, day, isoDate, longDay, pln, time, today } from './format'
import { Flag } from './Flag'
import { Pass, PassRoute } from './Pass'
import { parseSide, PlacePicker, sideText, type Side } from './Places'
import { useStored } from './Filters'
import { Ball, Calendar, Clock, External, Hourglass, Landing, Pin, TakeOff, Bed } from './icons'
import type { Fare, Fixture, Journey, MatchQuery, MatchResult, NearAirport, Origin, StayInfo, Team, TransitInfo } from './types'
import { usePolling } from './usePolling'
import { WatchStar } from './Watched'
import { AFTER, ShareButton, shareUrl, type MatchShare, type Venue } from './share'
import { lang, pl, plural, t as tr } from './i18n'

const NATIONS: Record<string, string> = { 'GB-ENG': tr('England', 'Anglia'), 'GB-SCT': tr('Scotland', 'Szkocja'), 'GB-WLS': tr('Wales', 'Walia'), 'GB-NIR': tr('Northern Ireland', 'Irlandia Północna'), XK: tr('Kosovo', 'Kosowo') }
export const teamCountry = (code: string) => NATIONS[code] ?? country(code)
const flagCode = (code: string) => code
const hm = (iso: string) => iso.slice(11, 16)
const people = (n: number) => (pl ? `${n} ${plural(n, 'osoba', 'osoby', 'osób')}` : `${n} traveller${n > 1 ? 's' : ''}`)
const minutes = (m: number) => (m >= 60 ? `${Math.floor(m / 60)} h ${String(m % 60).padStart(2, '0')} min` : `${m} min`)

/**
 * "Fly to a match": pick a club (and one of its fixtures) or any city, the kickoff, and where you fly from.
 * Shows airports near the stadium in any country with the latest landing (1 h + 1 min per km), public transport to the
 * stadium, flights there and back – also with one change – and the cheapest trips.
 */
export function MatchView({ origin, initial }: { origin: Origin; initial?: MatchShare }) {
  // a shared link: its settings become this page's settings (read by the stored fields below)
  useState(() => {
    if (!initial) return
    const put = (k: string, v: string | undefined) => { if (v !== undefined) localStorage.setItem(k, v) }
    put('match-country', initial.teamCc); put('match-team', initial.team)
    put('match-from', JSON.stringify(initial.out)); put('match-back', JSON.stringify(initial.back))
    put('match-radius', String(initial.radius)); put('match-before', String(initial.before)); put('match-after', initial.after)
    put('match-trip', initial.oneWay ? 'oneway' : initial.backOnly ? 'back' : 'return'); put('match-travellers', String(initial.travellers))
  })
  // the stadium of a shared search – until another team, fixture or city is picked
  const [sharedVenue, setSharedVenue] = useState<Venue | null>(initial?.venue ?? null)
  const [teams, setTeams] = useState<Team[]>([])
  const [teamCc, setTeamCc] = useStored<string>('match-country', 'IT')
  const [teamId, setTeamId] = useStored<string>('match-team', '')
  const [fixtures, setFixtures] = useState<Fixture[] | null>(null)
  const [fixture, setFixture] = useState<Fixture | null>(null)
  const [mode, setModeState] = useState<'team' | 'place'>(initial?.mode ?? 'team')
  const [place, setPlaceState] = useState<Origin | null>(initial?.place ? { airport: initial.place, only: false } : null)
  const [date, setDate] = useState(initial?.date ?? '')
  const [kick, setKick] = useState(initial?.kick ?? '20:00')
  const [outText, setOutText] = useStored<string>('match-from', HOME.cc)
  const [backText, setBackText] = useStored<string>('match-back', '{"kind":"same"}')
  const out = parseSide(outText, { kind: 'country', cc: HOME.cc })
  const back = parseSide(backText, { kind: 'same' })
  const setOut = (s: Side) => setOutText(JSON.stringify(s))
  const setBack = (s: Side) => setBackText(JSON.stringify(s))
  const [radiusText, setRadius] = useStored<string>('match-radius', '250')
  const radius = Number(radiusText) || 250
  const [beforeText, setBefore] = useStored<string>('match-before', '2')
  const before = Number(beforeText)
  const [afterText, setAfter] = useStored<string>('match-after', '1')
  const after = AFTER.includes(afterText) ? afterText : '1'
  const [changes, setChanges] = useState(initial?.changes ?? false)
  const setMode = (m: 'team' | 'place') => { setModeState(m); setSharedVenue(null) }
  const setPlace = (o: Origin) => { setPlaceState(o); setSharedVenue(null) }
  const [tripText, setTrip] = useStored<string>('match-trip', 'return')
  const oneWay = tripText === 'oneway', backOnly = tripText === 'back'
  const [sortText, setSort] = useStored<string>('match-sort', 'price')
  const byKm = sortText === 'distance'
  const [peopleText, setPeople] = useStored<string>('match-travellers', '1')
  const travellers = Number(peopleText) || 1
  const [homeCountries, setHomeCountries] = useState<string[]>([])
  const [moreOpen, setMoreOpen] = useState(false)
  const [retry, setRetry] = useState(0)

  const [teamsError, setTeamsError] = useState(false)
  const [hot, setHot] = useState<Fixture[]>([])
  useEffect(() => { api.hot(HOME.cc).then(setHot).catch(() => {}) }, [])
  // a hot match just picked: its fixture is marked once the home club's list is there
  const wanted = useRef<string | null>(null)
  // the club list; tried again a few times (e.g. the server was just restarting)
  useEffect(() => {
    let stop = false
    const load = (left: number) => api.teams().then(t => { if (!stop) { setTeams(t); setTeamsError(false) } })
      .catch(() => { if (stop) return; if (left > 0) setTimeout(() => load(left - 1), 1500); else setTeamsError(true) })
    load(5)
    return () => { stop = true }
  }, [retry])
  useEffect(() => {
    api.listed().then(l => setHomeCountries([...new Set(l.map(a => a.country))].sort((a, b) => country(a).localeCompare(country(b), lang)))).catch(() => {})
  }, [])

  const countries = useMemo(() => [...new Set(teams.map(t => t.country))].sort((a, b) => teamCountry(a).localeCompare(teamCountry(b), lang)), [teams])
  const cc = countries.includes(teamCc) ? teamCc : countries.includes('IT') ? 'IT' : countries[0] ?? ''
  const inCountry = useMemo(() => teams.filter(t => t.country === cc).sort((a, b) => a.name.localeCompare(b.name, lang)), [teams, cc])
  const team = teams.find(t => t.id === teamId) ?? null
  const sharedVenueRef = useRef(sharedVenue); sharedVenueRef.current = sharedVenue
  const dateRef = useRef(date); dateRef.current = date

  useEffect(() => {
    setFixtures(null); setFixture(null)
    if (!team) return
    let stop = false
    api.fixtures(team.id).then(r => {
      if (stop) return
      setFixtures(r.fixtures)
      const w = r.fixtures.find(f => f.kickoffUtc === wanted.current)
      wanted.current = null
      if (w) { pick(w); return }
      // a shared match: mark its fixture (same day, same stadium) in the list
      const v = sharedVenueRef.current
      if (v) setFixture(r.fixtures.find(f => f.kickoffLocal.slice(0, 10) === dateRef.current && f.homeTeam && Math.abs(f.homeTeam.lat - v.lat) < 0.01 && Math.abs(f.homeTeam.lon - v.lon) < 0.01) ?? null)
    }).catch(() => { if (!stop) setFixtures([]) })
    return () => { stop = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [team?.id])

  // after a match is picked, the page goes down to the flights (the fixture list can be long, above all on a phone)
  const toResults = useRef<'no' | 'search' | 'found'>('no')
  const pick = (f: Fixture) => {
    toResults.current = 'search'
    setFixture(f); setSharedVenue(null)
    setDate(f.kickoffLocal.slice(0, 10))
    setKick(f.kickoffKnown ? hm(f.kickoffLocal) : '20:00')
  }

  const pickHot = (f: Fixture) => {
    const h = f.homeTeam!
    // a two-day trip: there on match day, home the day after
    setBefore('0'); setAfter('1'); setTrip('return'); setBack({ kind: 'same' })
    if (team?.id === h.id) { pick(fixtures?.find(x => x.kickoffUtc === f.kickoffUtc) ?? f); return }
    wanted.current = f.kickoffUtc
    setTeamCc(h.country); setTeamId(h.id); setSharedVenue(null)
  }

  // the stadium: the home team's ground of the picked fixture, the picked club's ground, or any city
  const venue: Venue | null = sharedVenue ?? (mode === 'place'
    ? (place ? { lat: place.airport.lat, lon: place.airport.lon, country: place.airport.country, name: place.airport.city || place.airport.name } : null)
    : fixture ? (fixture.homeTeam ? { lat: fixture.homeTeam.lat, lon: fixture.homeTeam.lon, country: fixture.homeTeam.country, name: fixture.homeTeam.venue ?? fixture.venue } : null)
    : team ? { lat: team.lat, lon: team.lon, country: team.country, name: team.venue ?? team.name } : null)

  const q: MatchQuery | null = venue && date && kick
    ? { lat: venue.lat, lon: venue.lon, country: venue.country.split('-')[0], kickoff: `${date}T${kick}`, out, back, radius, changes, before, after, oneWay, backOnly, travellers }
    : null
  const key = q ? JSON.stringify(q) : null
  const { data: all, error, loading } = usePolling(key, () => api.match(q!))
  // the cities to leave from with flights in time, the cheapest first; the choice is kept for the next match too
  const cities = useMemo(() => all?.backOnly ? leaveCities(all.back, true) : leaveCities(all?.there ?? []), [all])
  const [leaveText, setLeave] = useStored<string>('match-leave', '')
  const leave = leaveText.split(',').filter(k => cities.some(x => x.key === k))
  // a phone shows the three cheapest (and the chosen ones), the rest after a tap; a wide screen has room for all
  const [allCities, setAllCities] = useState(false)
  const hiddenCities = cities.filter((x, i) => i >= 3 && !leave.includes(x.key)).length
  const manyCities = cities.length > 4
  const toggleLeave = (k: string) => setLeave((leave.includes(k) ? leave.filter(x => x !== k) : [...leave, k]).join(','))
  const data = useMemo(() => (all ? fromCities(all, leave) : all), [all, leave.join(',')])   // eslint-disable-line react-hooks/exhaustive-deps -- the list is its text
  // airports with flights there or back, and the 3 nearest; the rest folded away (their bus is asked only when opened)
  const used = new Set((data ? [...data.there, ...data.back] : []).map(j => j.near.iata))
  const mainNear = (data?.near ?? []).filter((n, i) => used.has(n.airport.iata) || i < 3)
  const otherNear = (data?.near ?? []).filter(n => !mainNear.includes(n))
  const fromLabel = sideText(out) + (backOnly ? '' : oneWay ? tr(', one way', ', w jedną stronę') : back.kind === 'same' ? '' : `, ${tr('back to', 'powrót do')} ${sideText(back)}`)
  // price, or the distance of the airport from the stadium (then price)
  const sortJ = (l: Journey[]) => byKm ? [...l].sort((a, b) => a.km - b.km || a.pln - b.pln) : l
  const trips = data ? (byKm ? [...data.trips].sort((a, b) => a.out.km + a.back.km - b.out.km - b.back.km || a.totalPln - b.totalPln) : data.trips) : []
  const s = data?.straights[0]
  const soFar = data ? soFarText(data) : ''
  const watchTitle = `${venue?.name ?? tr('Match', 'Mecz')}, ${date ? day(`${date}T12:00:00`) : ''}`
  // the straight trip is shown on its own – not again among the alternatives
  // landing airports to choose from (nearest the stadium first); none chosen = all; a new search shows all again
  const [onlyTo, setOnlyTo] = useState<string[]>([])
  const [onlyKey, setOnlyKey] = useState(key)
  if (onlyKey !== key) { setOnlyKey(key); setOnlyTo([]) }
  const landing = (data?.near ?? []).map(n => n.airport).filter(a => (data!.backOnly ? data!.back : data!.there).some(j => j.near.iata === a.iata))
  const shown = (iata: string) => onlyTo.length === 0 || onlyTo.includes(iata)
  const toggleTo = (iata: string) => setOnlyTo(l => (l.includes(iata) ? l.filter(x => x !== iata) : [...l, iata]))
  const alt = (s && s.back ? trips.filter(t => !(sameJ(t.out, s.out) && sameJ(t.back, s.back!))) : trips).filter(t => shown(t.out.near.iata))
  // down once when the search starts ("Looking for flights…"), and again when the first results come in
  useEffect(() => {
    const step = toResults.current
    if (step === 'no' || !(loading || data)) return
    toResults.current = data ? 'no' : 'found'
    if (step === 'found' && !data) return
    requestAnimationFrame(() => document.getElementById('match-results')?.scrollIntoView({ block: 'start' }))
  }, [loading, data])

  return (
    <>
      <div className="chips" role="group" aria-label={tr('The match', 'Mecz')}>
        <button type="button" className="chip" aria-pressed={mode === 'team'} onClick={() => setMode('team')}><Ball size={15} /> {tr('Pick a team', 'Wybierz drużynę')}</button>
        <button type="button" className="chip" aria-pressed={mode === 'place'} onClick={() => setMode('place')}><Pin size={15} /> {tr('Any city', 'Dowolne miasto')}</button>
      </div>

      <div className="search-row">
        {mode === 'team' ? (
          <>
            <label className="field"><span>{tr('Country', 'Kraj')}</span>
              <select value={cc} onChange={e => { setTeamCc(e.target.value); setTeamId(''); setSharedVenue(null) }} aria-label={tr('Team country', 'Kraj drużyny')} disabled={teams.length === 0}>
                {teams.length === 0 && <option value="">{tr('Loading…', 'Wczytuję…')}</option>}
                {countries.map(c => <option key={c} value={c}>{teamCountry(c)}</option>)}
              </select>
            </label>
            <label className="field"><span><Ball size={16} /> {tr('Team', 'Drużyna')}</span>
              <select value={teamId} onChange={e => { setTeamId(e.target.value); setSharedVenue(null) }} aria-label={tr('Team', 'Drużyna')}>
                <option value="">{tr('Pick a team…', 'Wybierz drużynę…')}</option>
                {inCountry.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}
              </select>
            </label>
          </>
        ) : (
          <AirportPicker label={tr('Match in (city)', 'Mecz w mieście')} value={place} onChange={setPlace} placeholder={tr('e.g. Sarajevo, Valencia', 'np. Sarajewo, Walencja')} cities={false} />
        )}
        <label className="field"><span>{tr('Match day', 'Dzień meczu')}</span>
          <input type="date" value={date} min={isoDate(today())} onChange={e => { setDate(e.target.value); setFixture(null) }} aria-label={tr('Match day', 'Dzień meczu')} />
        </label>
        <label className="field"><span><Clock size={16} /> {tr('Kickoff (local)', 'Początek (czas lokalny)')}</span>
          <input type="time" value={kick} onChange={e => setKick(e.target.value)} aria-label={tr('Kickoff', 'Początek meczu')} />
        </label>
      </div>

      {mode === 'team' && team && (
        <section className="card" aria-label={tr('Fixtures', 'Terminarz')}>
          <h3><Flag code={flagCode(team.country)} /> {team.name} <small className="muted">· {team.league} · {team.venue ?? '—'}{team.city ? `, ${team.city}` : ''}</small></h3>
          {fixtures === null && <p className="loading">{tr(`Looking for ${team.name}'s matches…`, `Szukam meczów: ${team.name}…`)}</p>}
          {fixtures?.length === 0 && <p className="muted">{tr(`No fixture list for this league – type the match day and kickoff above (the stadium is ${team.venue ?? `${team.name}'s ground`}).`, `Brak terminarza tej ligi – wpisz powyżej dzień i godzinę meczu (stadion: ${team.venue ?? team.name}).`)}</p>}
          {fixtures && fixtures.length > 0 && (
            <ul className="fixtures">
              {fixtures.slice(0, 12).map(f => (
                <li key={f.kickoffUtc + f.home}>
                  <button type="button" className="fixture" aria-pressed={fixture === f} onClick={() => pick(f)}>
                    <b>{day(f.kickoffLocal)}{f.kickoffKnown ? `, ${hm(f.kickoffLocal)}` : ''}</b>
                    <span>{f.home} – {f.away}</span>
                    <small className="muted">{f.competition}{f.venue ? ` · ${f.venue}` : ''}{f.kickoffKnown ? '' : tr(' · time not set yet', ' · godzina jeszcze nieustalona')}</small>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {fixture && !fixture.homeTeam && <p className="note">{tr(`We don't know where ${fixture.home} plays – switch to “Any city” and pick the city of the match.`, `Nie wiemy, gdzie gra ${fixture.home} – przełącz na „Dowolne miasto” i wybierz miasto meczu.`)}</p>}
          {fixture && !fixture.kickoffKnown && <p className="note">{tr("The kickoff time is not set yet – 20:00 is assumed, change it above when it's known.", 'Godzina meczu nie jest jeszcze ustalona – przyjmujemy 20:00, zmień ją powyżej, gdy będzie znana.')}</p>}
        </section>
      )}

      {mode === 'team' && !date && hot.length > 0 && (
        <section className="hot" aria-label={tr('Hot matches', 'Gorące mecze')}>
          <h3>🔥 {tr('Hot hits in 2 days', 'Gorące hity w 2 dni')}</h3>
          <p className="small muted">{tr('Fly out on match day, home the day after – from', 'Wylot w dniu meczu, powrót dzień po – wylot:')} {sideText(out)}</p>
          <ul>
            {hot.map(f => (
              <li key={f.kickoffUtc + f.home}>
                <button type="button" className="hot-match" onClick={() => pickHot(f)}>
                  <small><Flag code={flagCode(f.homeTeam!.country)} /> {f.competition}</small>
                  <b>{f.homeTeam!.name} – {f.awayTeam?.name ?? f.away}</b>
                  <span>{day(f.kickoffLocal)}, {hm(f.kickoffLocal)}</span>
                  <span className="muted">{f.homeTeam!.venue ?? f.venue}{f.homeTeam!.city ? `, ${f.homeTeam!.city}` : ''}</span>
                  <em>{tr('See flights', 'Zobacz loty')} →</em>
                </button>
              </li>
            ))}
          </ul>
        </section>
      )}

      <div className="search-row">
        <PlacePicker label={backOnly ? tr('Fly back to', 'Powrót do') : tr('Fly out of', 'Wylot z')} value={out.kind === 'same' ? { kind: 'country', cc: HOME.cc } : out} onChange={setOut}
          countries={homeCountries} home={origin.airport} />
        <label className="field"><span><Landing size={16} /> {tr('Trip', 'Podróż')}</span>
          <select value={tripText} onChange={e => setTrip(e.target.value)} aria-label={tr('Trip', 'Podróż')}>
            <option value="return">{tr('There and back', 'Tam i z powrotem')}</option><option value="oneway">{tr('One way – only there', 'W jedną stronę – tylko tam')}</option><option value="back">{tr('Only back – after the match', 'Tylko powrót – po meczu')}</option>
          </select>
        </label>
        {!oneWay && !backOnly && <PlacePicker label={tr('Fly back to', 'Powrót do')} value={back} onChange={setBack} countries={homeCountries} home={origin.airport} back />}
        <label className="field"><span><Pin size={16} /> {tr('Airports up to', 'Lotniska do')}</span>
          <select value={radius} onChange={e => setRadius(e.target.value)} aria-label={tr('Airports up to', 'Lotniska do')}>
            {[100, 250, 500].map(k => <option key={k} value={k}>{k} {tr('km from the stadium', 'km od stadionu')}</option>)}
          </select>
        </label>
        {!backOnly && <label className="field"><span><Calendar size={16} /> {tr('Leaving home', 'Wylot z domu')}</span>
          <select value={before} onChange={e => setBefore(e.target.value)} aria-label={tr('Leaving home', 'Wylot z domu')}>
            <option value={0}>{tr('On match day', 'W dniu meczu')}</option><option value={1}>{tr('The day before or match day', 'Dzień przed albo w dniu meczu')}</option><option value={2}>{tr('Up to 2 days before', 'Do 2 dni przed')}</option>
          </select>
        </label>}
        {!oneWay && <label className="field"><span><Landing size={16} /> {tr('Coming back', 'Powrót')}</span>
          <select value={after} onChange={e => setAfter(e.target.value)} aria-label={tr('Coming back', 'Powrót')}>
            <option value="0">{tr('The same night', 'Tej samej nocy')}</option><option value="1">{tr('Up to 1 day after', 'Do 1 dnia po')}</option><option value="2">{tr('Up to 2 days after', 'Do 2 dni po')}</option>
            <option value="2-5">{tr('2 to 5 days after', 'Od 2 do 5 dni po')}</option><option value="5-7">{tr('5 to 7 days after', 'Od 5 do 7 dni po')}</option>
          </select>
        </label>}
        <label className="check"><input type="checkbox" checked={changes} onChange={e => setChanges(e.target.checked)} /> {tr('Also with one change', 'Także z jedną przesiadką')}</label>
        {venue && date && <ShareButton title={`${tr('Flights to', 'Loty na')} ${venue.name}`} url={() => shareUrl(origin, { tab: 'match', match: {
          mode, team: mode === 'team' ? team?.id : undefined, teamCc: mode === 'team' ? cc : undefined, place: mode === 'place' ? place?.airport : undefined,
          venue, date, kick, out, back, oneWay, backOnly, travellers, radius, before, after, changes,
        } })} />}
      </div>

      {teamsError && mode === 'team' && (
        <p className="error">{tr("Couldn't load the list of clubs.", 'Nie udało się wczytać listy klubów.')} <button type="button" className="btn" onClick={() => { setTeamsError(false); setRetry(r => r + 1) }}>{tr('Try again', 'Spróbuj ponownie')}</button></p>
      )}
      {!venue && <p className="muted">{mode === 'team' ? tr('Pick a team – then one of its matches, or type the day and kickoff.', 'Wybierz drużynę – potem jeden z jej meczów albo wpisz dzień i godzinę.') : tr('Pick the city of the match.', 'Wybierz miasto meczu.')}</p>}
      {venue && !date && <p className="muted">{tr('Pick one of the matches above or type the match day.', 'Wybierz jeden z meczów powyżej albo wpisz dzień meczu.')}</p>}
      <div id="match-results" />
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">{backOnly ? <>{tr('Looking for flights back to', 'Szukam lotów powrotnych do:')} {fromLabel}…</> : <>{tr('Looking for flights from', 'Szukam lotów – wylot:')} {fromLabel}{tr(' to ', ', stadion: ')}{venue?.name}…</>}</p>}
      {data && q && venue && (
        <>
          <p className="summary">
            {tr('Kickoff', 'Początek')} <b>{longDay(data.kickoffLocal)} {data.kickoffLocal.slice(0, 4)}, {hm(data.kickoffLocal)}</b> {tr('local time', 'czasu lokalnego')} · {venue.name} · {backOnly ? tr('flying back to', 'powrót do:') : tr('flying from', 'wylot:')} {fromLabel}
          </p>
          {data.pending > 0 && <Checking left={data.pending} />}
          {data.pending === 0 && !data.backOnly && data.there.length === 0 && before < 2 && (
            <p className="note">{before === 0 ? tr('No flight on match day gets there in time.', 'Żaden lot w dniu meczu nie zdąży.') : tr('No flight in time on these days.', 'Żaden lot w te dni nie zdąży.')} <button type="button" className="btn" onClick={() => setBefore(String(before + 1))}>{tr('Leave a day earlier', 'Wyleć dzień wcześniej')}</button></p>
          )}
          {cities.length > 1 && (
            <div className="field land-filter" role="group" aria-label={data.backOnly ? tr('Coming back to', 'Powrót do miasta') : tr('Leaving from', 'Wylot z miasta')}>
              <span>{data.backOnly ? <><Landing size={16} /> {tr('Coming back to', 'Powrót do miasta')}</> : <><TakeOff size={16} /> {tr('Leaving from', 'Wylot z miasta')}</>}</span>
              <div className={`chips wrap ${manyCities && !allCities ? 'few' : ''}`}>
                <button type="button" className="chip" aria-pressed={leave.length === 0} onClick={() => setLeave('')}>{tr('All cities', 'Wszystkie miasta')}</button>
                {cities.map((x, i) => <button key={x.key} type="button" className={`chip ${i >= 3 && !leave.includes(x.key) ? 'rest' : ''}`} aria-pressed={leave.includes(x.key)} onClick={() => toggleLeave(x.key)}>{x.city} <small>{tr('from', 'od')} {pln(x.pln)}</small></button>)}
                {manyCities && <button type="button" className="chip ghost more-cities" aria-expanded={allCities} onClick={() => setAllCities(!allCities)}>{allCities ? tr('Fewer', 'Mniej') : tr(`${hiddenCities} more`, `Więcej (${hiddenCities})`)} {allCities ? '▴' : '▾'}</button>}
              </div>
            </div>
          )}
          <Found data={data} />
          <div className="match-controls">
          <label className="field sort-field"><span>{tr('Sort by', 'Sortuj wg')}</span>
            <select value={sortText} onChange={e => setSort(e.target.value)} aria-label={tr('Sort by', 'Sortuj wg')}>
              <option value="price">{tr('Price – cheapest first', 'Cena – najtańsze najpierw')}</option><option value="distance">{tr('Distance – airport nearest the stadium first', 'Odległość – lotnisko najbliżej stadionu najpierw')}</option>
            </select>
          </label>
          {!data.backOnly && <label className="field sort-field"><span><Bed size={16} /> {tr('Hotel for', 'Hotel dla')}</span>
            <select value={travellers} onChange={e => setPeople(e.target.value)} aria-label={tr('Hotel for', 'Hotel dla')}>
              {[1, 2, 3, 4, 5, 6].map(n => <option key={n} value={n}>{people(n)}</option>)}
            </select>
          </label>}
          </div>
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}


          {s && (
            <section id="match-straight" aria-label={tr('Straight to the city', 'Prosto do miasta')}>
              <h2 className="section-title">{tr('Straight to', 'Prosto do:')} {s.out.near.city}</h2>
              <ul className="cards">
                <Pass tone="good" label={`${tr('Straight to', 'Prosto do:')} ${s.out.near.city}`}
                  main={<>
                    <div className="pass-head"><span>{tr('From', 'Wylot:')} {s.out.legs[0].from.city}</span><span className="muted">{tr('no change', 'bez przesiadki')} · {s.out.km} {tr('km from the stadium', 'km od stadionu')}</span></div>
                    <PassRoute from={s.out.legs[0].from} to={s.out.near} />
                    <JourneyLegs j={s.out} icon={<TakeOff size={16} />} />
                    {s.back && <JourneyLegs j={s.back} icon={<Landing size={16} />} />}
                    {!data.oneWay && !s.back && <p className="small muted">{tr('No flight back on these days.', 'Brak lotu powrotnego w te dni.')}</p>}
                    {!data.oneWay && s.back && !s.backStraight && data.pending === 0 && <p className="small muted">{tr(`Nothing flies straight back from ${s.out.near.city} on these days – this is the cheapest way back.`, `W te dni nic nie leci prosto z powrotem z miasta ${s.out.near.city} – to najtańszy powrót.`)}</p>}
                    {s.stay && <StayLine s={s.stay} back={s.back} travellers={travellers} />}
                  </>}
                  stub={<><small className="stub-k">{data.oneWay || !s.back ? tr('One way', 'W jedną stronę') : tr('Return, total', 'Tam i z powrotem, razem')}</small><b className="price-big">{pln(s.totalPln)}</b>
                    <WatchStar fares={[...s.out.legs, ...(s.back?.legs ?? [])]} title={watchTitle} /></>} />
              </ul>
            </section>
          )}

          {landing.length > 1 && (
            <div className="field land-filter" role="group" aria-label={data.backOnly ? tr('Flying back from', 'Powrót z lotniska') : tr('Landing at', 'Przylot na')}>
              <span>{data.backOnly ? tr('Flying back from', 'Powrót z lotniska') : tr('Landing at', 'Przylot na')}</span>
              <div className="chips wrap">
                <button type="button" className="chip" aria-pressed={onlyTo.length === 0} onClick={() => setOnlyTo([])}>{tr('All airports', 'Wszystkie lotniska')}</button>
                {landing.map(a => <button key={a.iata} type="button" className="chip" aria-pressed={onlyTo.includes(a.iata)} onClick={() => toggleTo(a.iata)}>{placeText(a)}</button>)}
              </div>
            </div>
          )}

          {alt.length > 0 && (
            <section aria-label={tr('Cheapest trips', 'Najtańsze wyjazdy')}>
              <h2 className="section-title">{s ? tr(`Other options – cheapest${soFar} there and back`, `Inne opcje – najtaniej${soFar} tam i z powrotem`) : tr(`Cheapest${soFar} there and back`, `Najtaniej${soFar} tam i z powrotem`)}</h2>
              <ul className="cards">
                {alt.map(t => (
                  <Pass key={`${journeyKey(t.out)}/${journeyKey(t.back)}`} tone="trip" label={`${tr('From', 'Wylot:')} ${t.out.legs[0].from.city}`}
                    main={<>
                      <div className="pass-head"><span>{tr('From', 'Wylot:')} {t.out.legs[0].from.city}</span><span className="muted">{tr('to', 'przylot:')} {t.out.near.city} · {tr('back from', 'powrót:')} {t.back.near.city}{t.back.legs.at(-1)!.to.city !== t.out.legs[0].from.city ? (pl ? ` → ${t.back.legs.at(-1)!.to.city}` : ` to ${t.back.legs.at(-1)!.to.city}`) : ''}</span></div>
                      <PassRoute from={t.out.legs[0].from} to={t.out.near} />
                      <JourneyLegs j={t.out} icon={<TakeOff size={16} />} />
                      <JourneyLegs j={t.back} icon={<Landing size={16} />} />
                      {t.stay && <StayLine s={t.stay} back={t.back} travellers={travellers} />}
                    </>}
                    stub={<><small className="stub-k">{tr('Return, total', 'Tam i z powrotem, razem')}</small><b className="price-big">{pln(t.totalPln)}</b>
                      <WatchStar fares={[...t.out.legs, ...t.back.legs]} title={watchTitle} /></>} />
                ))}
              </ul>
            </section>
          )}

          {!data.backOnly && <JourneyList id="match-there" watch={`${watchTitle} – there`} title={tr('Getting there – landing in time', 'Dolot – lądowanie na czas')} list={sortJ(data.there.filter(j => shown(j.near.iata)))} empty={data.pending > 0 ? tr('Still checking…', 'Jeszcze sprawdzam…') : tr('No flight lands in time – try a bigger radius, one change, or flying from the whole country.', 'Żaden lot nie ląduje na czas – zwiększ promień, dodaj przesiadkę albo wylot z całego kraju.')} />}
          {!data.oneWay && <JourneyList id="match-back" watch={`${watchTitle} – back`} title={tr('Getting back – after the match', 'Powrót – po meczu')} list={sortJ(data.backOnly ? data.back.filter(j => shown(j.near.iata)) : data.back)} empty={data.pending > 0 ? tr('Still checking…', 'Jeszcze sprawdzam…') : tr('No flight back on the days you picked.', 'Brak lotu powrotnego w wybrane dni.')} />}
          <section aria-label={tr('Airports near the stadium', 'Lotniska blisko stadionu')}>
            <h2 className="section-title">{tr('Airports near the stadium', 'Lotniska blisko stadionu')}</h2>
            <p className="small muted">{data.backOnly ? tr('After the match count 2 hours, then 1 hour + 1 minute per km to the airport.', 'Po meczu liczymy 2 godziny, a potem 1 godzinę + 1 minutę na każdy km do lotniska.') : tr('Bus or train from each airport to the stadium. Land at least 1 hour + 1 minute per km before kickoff – the time to get to the stadium.', 'Wyląduj co najmniej 1 godzinę + 1 minutę na każdy km przed meczem – to czas na dojazd na stadion.')}</p>
            <ul className="near-list">
              {mainNear.map(n => <NearCard key={n.airport.iata} n={n} q={q} />)}
            </ul>
            {otherNear.length > 0 && (
              <details className="unsure" onToggle={e => setMoreOpen((e.target as HTMLDetailsElement).open)}>
                <summary>{tr(`${otherNear.length} more airport${otherNear.length > 1 ? 's' : ''} without flights from ${sideText(out)} on these days`, `Jeszcze ${otherNear.length} ${plural(otherNear.length, 'lotnisko', 'lotniska', 'lotnisk')} bez lotów z: ${sideText(out)} w te dni`)}</summary>
                {moreOpen && <ul className="near-list">{otherNear.map(n => <NearCard key={n.airport.iata} n={n} q={q} />)}</ul>}
              </details>
            )}
          </section>

          {!data.changes && <p className="small muted">{tr('Showing direct flights. Tick “Also with one change” for connections at a hub on separate tickets.', 'Pokazujemy loty bezpośrednie. Zaznacz „Także z jedną przesiadką”, żeby zobaczyć połączenia przez inne lotnisko na osobnych biletach.')}</p>}
        </>
      )}
    </>
  )
}

/** The cities (all their airports together) with a flight in time and the cheapest price, the cheapest city first; home – the cities of the way back. */
export function leaveCities(there: Journey[], home = false): { key: string; city: string; pln: number }[] {
  const m = new Map<string, { key: string; city: string; pln: number }>()
  for (const j of there) {
    const a = home ? j.legs.at(-1)!.to : j.legs[0].from, x = m.get(a.cityKey)
    if (!x || j.pln < x.pln) m.set(a.cityKey, { key: a.cityKey, city: a.city, pln: j.pln })
  }
  return [...m.values()].sort((a, b) => a.pln - b.pln)
}

/** The results from the chosen cities only (none chosen – all, and then just the cheapest of the long lists). */
export function fromCities(d: MatchResult, cities: string[]): MatchResult {
  if (cities.length === 0) return { ...d, there: d.there.slice(0, 40), back: d.back.slice(0, 40), trips: d.trips.slice(0, 15) }
  const from = (j: Journey) => cities.includes(j.legs[0].from.cityKey)
  return {
    ...d, there: d.there.filter(from), trips: d.trips.filter(t => from(t.out)), straights: d.straights.filter(x => from(x.out)),
    back: d.sameCity ? d.back.filter(j => cities.includes(j.legs.at(-1)!.to.cityKey)) : d.back.slice(0, 40),   // home again, unless another way back was asked for
  }
}

/** While Ryanair and Wizz Air are still being asked, "cheapest" is only the cheapest so far. */
const soFarText = (d: MatchResult) => (d.pending > 0 ? tr(' so far', ' do tej pory') : '')

/** How much is still to be asked; the longest queue seen in this search is the whole. */
function Checking({ left }: { left: number }) {
  const [all, setAll] = useState(left)
  if (left > all) setAll(left)
  return (
    <div className="progress" role="status">
      <Hourglass size={16} />
      <div>
        {tr(`Checking Ryanair and Wizz Air – ${left} left. Cheaper flights may still appear.`, `Sprawdzam Ryanaira i Wizz Aira – zostało ${left}. Mogą się jeszcze pojawić tańsze loty.`)}
        <progress max={all} value={all - left} aria-label={tr('Timetables checked', 'Sprawdzone rozkłady')} />
      </div>
    </div>
  )
}

/** What was found, in one place at the top: how many flights land in time, the cheapest, and a jump to them. */
function Found({ data }: { data: MatchResult }) {
  const soFar = soFarText(data)
  const go = (id: string) => document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  const cheapest = (l: Journey[]) => l.reduce<Journey | null>((m, j) => (!m || j.pln < m.pln ? j : m), null)
  const there = cheapest(data.there), back = cheapest(data.back)
  if (data.backOnly && !back) return data.pending > 0 ? null : <p className="found found-none">{tr('No flight back on the days you picked – see the tips below.', 'Brak lotu powrotnego w wybrane dni – zobacz podpowiedzi niżej.')}</p>
  if (!there && !data.backOnly && data.pending > 0) return null
  if (!there && !data.backOnly) return <p className="found found-none">{tr('No flight lands in time – see the tips below.', 'Żaden lot nie ląduje na czas – zobacz podpowiedzi niżej.')}</p>
  const line = (j: Journey) => `${placeText(j.legs[0].from)} → ${placeText(j.legs.at(-1)!.to)}, ${day(j.legs[0].departure)} ${hm(j.legs[0].departure)}`
  return (
    <div className="found" role="status">
      <p>
        {there && <>✈️ <b>{data.there.length}</b> {pl ? plural(data.there.length, 'lot ląduje', 'loty lądują', 'lotów ląduje') : `flight${data.there.length > 1 ? 's land' : ' lands'}`} {tr('in time', 'na czas')} · {tr(`cheapest${soFar}`, `najtańszy${soFar}`)} <b>{pln(there.pln)}</b> <span className="muted">({line(there)})</span></>}
        {!data.oneWay && back && <>{there && <br />}↩️ <b>{data.back.length}</b> {pl ? plural(data.back.length, 'lot powrotny', 'loty powrotne', 'lotów powrotnych') : `flight${data.back.length > 1 ? 's' : ''} back`} · {tr(`cheapest${soFar}`, `najtańszy${soFar}`)} <b>{pln(back.pln)}</b> <span className="muted">({line(back)})</span></>}
      </p>
      <div className="found-go">
        {data.straights.length > 0 && <button type="button" className="btn primary" onClick={() => go('match-straight')}>{tr('Best option ↓', 'Najlepsza opcja ↓')}</button>}
        {there && <button type="button" className={data.straights.length > 0 ? 'btn' : 'btn primary'} onClick={() => go('match-there')}>{tr('All flights there ↓', 'Wszystkie loty tam ↓')}</button>}
        {!data.oneWay && back && <button type="button" className={there ? 'btn' : 'btn primary'} onClick={() => go('match-back')}>{tr('Flights back ↓', 'Loty powrotne ↓')}</button>}
      </div>
    </div>
  )
}

function NearCard({ n, q }: { n: NearAirport; q: MatchQuery }) {
  const [transit, setTransit] = useState<TransitInfo | null | undefined>(undefined)
  useEffect(() => {
    let stop = false
    setTransit(undefined)
    api.transit(n.airport.iata, q).then(t => { if (!stop) setTransit(t) }).catch(() => { if (!stop) setTransit(null) })
    return () => { stop = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [n.airport.iata, q.lat, q.lon, q.kickoff])
  return (
    <li className="near">
      <Flag code={n.airport.country} />
      <div>
        <b>{n.airport.city} ({n.airport.iata})</b> <span className="muted">· {n.km} km · {q.backOnly ? <>{tr('fly back from', 'wylot najwcześniej')} <b>{day(n.leaveFrom)} {hm(n.leaveFrom)}</b></> : <>{tr('land by', 'wyląduj do')} <b>{day(n.landBy)} {hm(n.landBy)}</b></>}</span>
        <div className="small">
          {transit === undefined && <span className="muted">{tr('Checking buses and trains…', 'Sprawdzam autobusy i pociągi…')}</span>}
          {transit === null && <span className="muted">{tr('No bus or train found in the free timetables – about', 'Nie znaleziono autobusu ani pociągu w darmowych rozkładach – około')} {minutes(n.marginMinutes - 60)} {tr('by road', 'drogą')}.</span>}
          {transit && <span>🚌 {transit.lines.join(' → ')} · <b>{minutes(transit.minutes)}</b>{transit.changes > 0 ? `, ${transit.changes} ${pl ? plural(transit.changes, 'przesiadka', 'przesiadki', 'przesiadek') : `change${transit.changes > 1 ? 's' : ''}`}` : ''}
            {transit.typical ? <span className="muted"> {tr("(typical – today's timetable)", '(typowo – wg dzisiejszego rozkładu)')}</span> : <span className="muted"> · {tr('leaves', 'odjazd')} {hm(transit.departLocal)}</span>}</span>}
        </div>
      </div>
      <a className="btn" href={n.directions} target="_blank" rel="noreferrer">{tr('How to get there', 'Jak dojechać')} <External size={14} /></a>
    </li>
  )
}

/** One journey: airline, both airports and the full time of every flight (a flight number comes back every day, and two flights can leave one airport at the same minute). */
const journeyKey = (j: Journey) => j.legs.map(l => `${l.airline}-${l.from.iata}-${l.to.iata}-${l.departure}`).join('|')

/** A big match has 40 flights each way: the best ones first, the rest on demand. */
const FIRST_ROWS = 8

function JourneyList({ id, title, list, empty, watch }: { id: string; title: string; list: Journey[]; empty: string; watch: string }) {
  const [all, setAll] = useState(false)
  const some = list.length > FIRST_ROWS + 2 && !all   // a button for one or two more would be silly
  return (
    <section id={id} aria-label={title}>
      <h2 className="section-title">{title}</h2>
      {list.length === 0 ? <p className="muted">{empty}</p> : (
        <ul className="fare-lines journeys">
          {(some ? list.slice(0, FIRST_ROWS) : list).map(j => (
            <li key={journeyKey(j)} className="fare-line">
              <div><JourneyLegs j={j} /></div>
              <div className="fare-line-side"><b className="price">{pln(j.pln)}</b>{!j.direct && <small className="muted">{tr('2 tickets', '2 bilety')}</small>}<WatchStar fares={j.legs} title={watch} /></div>
            </li>
          ))}
        </ul>
      )}
      {some && <button type="button" className="btn more-rows" onClick={() => setAll(true)}>{tr(`Show all ${list.length} flights`, `Pokaż wszystkie loty (${list.length})`)} ↓</button>}
    </section>
  )
}

/** The night(s) of the trip: where and when, and a hotel search on Booking.com (no prices here – they change by the minute). */
function StayLine({ s, back, travellers }: { s: StayInfo; back: Journey | null; travellers: number }) {
  const d = (x: string) => day(`${x}T12:00:00`)
  return (
    <div className="stay" role="group" aria-label={tr('Hotel', 'Hotel')}>
      <p>
        <Bed size={16} /> <b>{pl ? `${s.nights} ${plural(s.nights, 'noc', 'noce', 'nocy')} – ${s.city}` : `${s.nights} night${s.nights > 1 ? 's' : ''} in ${s.city}`}</b> <span className="muted">· {d(s.checkIn)} → {d(s.checkOut)} · {people(travellers)}</span>
      </p>
      {s.byTheAirport && back && <p className="small muted">{tr(`Your flight back leaves ${back.near.city} at ${time(back.legs[0].departure)} – sleep there, close to the airport, and go after the match.`, `Lot powrotny odlatuje z miasta ${back.near.city} o ${time(back.legs[0].departure)} – nocuj tam, blisko lotniska, i jedź tam po meczu.`)}</p>}
      {s.earlyFlight && <p className="small muted">{tr('The flight back is before 7:00 – you may prefer the night at the airport or the first bus to it instead of a hotel.', 'Lot powrotny jest przed 7:00 – może lepiej noc na lotnisku albo pierwszy autobus na lotnisko zamiast hotelu.')}</p>}
      <div className="stay-links">
        <a className="btn" href={s.booking} target="_blank" rel="noreferrer">{tr('Hotels on Booking.com', 'Hotele na Booking.com')} <External size={14} /></a>
        <a className="btn" href={s.map} target="_blank" rel="noreferrer">{tr('Hotels on the map', 'Hotele na mapie')} <External size={14} /></a>
      </div>
    </div>
  )
}

const sameJ = (a: Journey, b: Journey) => a.legs.map(l => l.from.iata + l.departure).join() === b.legs.map(l => l.from.iata + l.departure).join()

const change = (a: Fare, b: Fare) => {
  const h = (new Date(b.departure).getTime() - new Date(a.arrival ?? a.departure).getTime()) / 36e5
  const hours = (Math.round(h * 10) / 10).toLocaleString(lang)
  return tr(`change at ${a.to.city} (${a.to.iata}), about ${hours} h – separate tickets, a delay is your risk`,
    `przesiadka w: ${a.to.city} (${a.to.iata}), około ${hours} h – osobne bilety, opóźnienie na Twoje ryzyko`)
}

function JourneyLegs({ j, icon }: { j: Journey; icon?: React.ReactNode }) {
  return (
    <div className="journey">
      {j.legs.map((f, i) => (
        <div key={i} className="leg">
          {icon ?? (i === 0 ? <TakeOff size={16} /> : <Landing size={16} />)}
          <span>
            <b>{day(f.departure)} {time(f.departure)}</b> {placeText(f.from)} → {placeText(f.to)}{f.arrival ? `\u00a0${time(f.arrival)}` : ''}{f.flightNumber ? ` · ${f.flightNumber}` : ''}
            <br /><Airline f={f} />{j.legs.length > 1 && f.pln != null ? <> · {pln(f.pln)}</> : null} · <a href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)}</a>
            {i < j.legs.length - 1 && <><br /><small className="muted">↳ {change(f, j.legs[i + 1])}</small></>}
            <CompareLinks links={f.compare} />
          </span>
        </div>
      ))}
    </div>
  )
}

