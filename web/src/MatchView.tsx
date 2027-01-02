import { useEffect, useMemo, useRef, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { HOME } from './home'
import { Airline, CompareLinks, OtherHome, Source, isWizz, linkLabel, placeText } from './FareRow'
import { ago, country, day, dayYear, isoDate, landing as landed, longDay, pln, time, today } from './format'
import { Flag } from './Flag'
import { Pass, PassRoute } from './Pass'
import { agrees, parseSide, PlacePicker, sideText, type Side } from './Places'
import { useStored } from './Filters'
import { Ball, Calendar, Clock, Filter, External, Hourglass, Landing, Pin, TakeOff, Bed } from './icons'
import type { Airport, Fare, Fixture, Journey, MatchQuery, MatchResult, CityPrice, NearAirport, Origin, StayInfo, Team, TransitInfo } from './types'
import { usePolling } from './usePolling'
import { WatchStar } from './Watched'
import { TeamSearch } from './TeamSearch'
import { FlightsOnly } from './FareRow'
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
export function MatchView({ origin, chosen, onFrom, initial }: {
  origin: Origin
  /** the departure just picked on another tab – this one follows it; onFrom tells the other tabs about a change made here */
  chosen: { origin: Origin; keep: boolean } | null; onFrom: (s: Side, keep: boolean) => void; initial?: MatchShare
}) {
  // a shared link: its settings become this page's settings (read by the stored fields below)
  useState(() => {
    if (!initial) return
    const put = (k: string, v: string | undefined) => { if (v !== undefined) localStorage.setItem(k, v) }
    put('match-country', initial.teamCc); put('match-team', initial.team)
    put('match-travellers', String(initial.travellers))
  })
  // settings of this one search only – a hot match (two days) or a shared link – over the ones kept for next time
  type Once = { out?: string; back?: string; radius?: string; before?: string; after?: string; trip?: string }
  const [once, setOnce] = useState<Once>(() => (initial ? {
    out: JSON.stringify(initial.out), back: JSON.stringify(initial.back), radius: String(initial.radius), before: String(initial.before), after: initial.after,
    trip: initial.oneWay ? 'oneway' : initial.backOnly ? 'back' : 'return',
  } : {}))
  // what is changed by hand is kept, and counts from now on
  const kept = (k: keyof Once, store: (v: string) => void) => (v: string) => { store(v); setOnce(o => ({ ...o, [k]: undefined })) }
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
  const [outKept, keepOut] = useStored<string>('match-from', HOME.cc)
  const outText = once.out ?? outKept, setOutText = kept('out', keepOut)
  const [backKept, keepBack] = useStored<string>('match-back', '{"kind":"same"}')
  const backText = once.back ?? backKept, setBackText = kept('back', keepBack)
  const out = parseSide(outText, { kind: 'country', cc: HOME.cc })
  const back = parseSide(backText, { kind: 'same' })
  const setOut = (s: Side) => setOutText(JSON.stringify(s))
  const setBack = (s: Side) => setBackText(JSON.stringify(s))
  useEffect(() => {
    if (chosen && !agrees(out, chosen.origin.airport)) {
      const o = chosen.origin
      const s: Side = out.kind === 'city' ? { kind: 'city', airport: o.airport, only: o.only, km: out.km } : { kind: 'country', cc: o.airport.country }
      if (chosen.keep) setOut(s); else setOnce(x => ({ ...x, out: JSON.stringify(s) }))
      return
    }
    onFrom(out, !once.out)
    // eslint-disable-next-line react-hooks/exhaustive-deps -- the side is its text
  }, [outText, chosen, onFrom])
  // another match: the settings of the last search go, the place you fly from stays
  const fresh = (o: Once): Once => ({ out: o.out })
  const [radiusKept, keepRadius] = useStored<string>('match-radius', '250')
  const radius = Number(once.radius ?? radiusKept) || 250, setRadius = kept('radius', keepRadius)
  const [beforeKept, keepBefore] = useStored<string>('match-before', '2')
  const before = Number(once.before ?? beforeKept), setBefore = kept('before', keepBefore)
  const [afterKept, keepAfter] = useStored<string>('match-after', '1')
  const afterText = once.after ?? afterKept, setAfter = kept('after', keepAfter)
  const after = AFTER.includes(afterText) ? afterText : '1'
  const [changes, setChanges] = useState(initial?.changes ?? false)
  const setMode = (m: 'team' | 'place') => { setModeState(m); setSharedVenue(null) }
  const setPlace = (o: Origin) => { setPlaceState(o); setSharedVenue(null) }
  const [tripKept, keepTrip] = useStored<string>('match-trip', 'return')
  const tripText = once.trip ?? tripKept, setTrip = kept('trip', keepTrip)
  const oneWay = tripText === 'oneway', backOnly = tripText === 'back'
  const [sortText, setSort] = useStored<string>('match-sort', 'price')
  const byKm = sortText === 'distance', byTime = sortText === 'time'
  const [peopleText, setPeople] = useStored<string>('match-travellers', '1')
  const travellers = Number(peopleText) || 1
  const [homeCountries, setHomeCountries] = useState<string[]>([])
  const [moreOpen, setMoreOpen] = useState(false)
  // once a match is picked the others fold away, so its flights are close
  const [allFixtures, setAllFixtures] = useState(false)
  const [retry, setRetry] = useState(0)

  const [teamsError, setTeamsError] = useState(false)
  const [hot, setHot] = useState<Fixture[]>([])
  const hotCc = out.kind === 'country' ? out.cc : HOME.cc
  useEffect(() => { let stop = false; api.hot(hotCc).then(h => { if (!stop) setHot(h) }).catch(() => {}); return () => { stop = true } }, [hotCc])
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
  const toResults = useRef<'no' | 'search' | 'found'>(initial?.venue && initial.date ? 'search' : 'no')   // a shared match opens on its flights
  const pick = (f: Fixture) => {
    toResults.current = 'search'
    setFixture(f); setSharedVenue(null)
    setDate(f.kickoffLocal.slice(0, 10))
    setKick(f.kickoffKnown ? hm(f.kickoffLocal) : '20:00')
  }

  const pickHot = (f: Fixture) => {
    const h = f.homeTeam!
    // a two-day trip: there on match day, home the day after
    setOnce(o => ({ ...fresh(o), before: '0', after: '1', trip: 'return', back: '{"kind":"same"}', radius: '250' }))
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
  const cities = all?.cities ?? []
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
  const leaves = (j: Journey) => j.legs[0].departure
  const sortJ = (l: Journey[]) => byTime ? [...l].sort((a, b) => leaves(a).localeCompare(leaves(b)) || a.pln - b.pln) : byKm ? [...l].sort((a, b) => a.km - b.km || a.pln - b.pln) : l
  const trips = data ? (byKm ? [...data.trips].sort((a, b) => a.out.km + a.back.km - b.out.km - b.back.km || a.totalPln - b.totalPln) : byTime ? [...data.trips].sort((a, b) => leaves(a.out).localeCompare(leaves(b.out)) || a.totalPln - b.totalPln) : data.trips) : []
  const s = data?.straights[0]
  // said only when it is true: no nearer airport on the list, there or back
  const nearest = !!s && !!data && [s.out, ...(s.back ? [s.back] : [])].every(j => j.near.iata === data.near[0]?.airport.iata)
  // the match by name on top of the results; a stadium alone when no fixture is known
  const matchName = fixture ? `${fixture.home} – ${fixture.away}` : team && mode === 'team' && !sharedVenue ? tr(`${team.name} – home match`, `${team.name} – mecz u siebie`) : venue ? tr(`Match in ${venue.name}`, `Mecz: ${venue.name}`) : ''
  const placeName = fixture?.homeTeam?.venue ?? venue?.name ?? ''
  const matchCity = fixture?.homeTeam?.city ?? (mode === 'team' ? team?.city : null)
  // tickets are sold by the home club
  const host = fixture ? fixture.homeTeam : mode === 'team' && !sharedVenue ? team : null
  const ticketSite = host?.site ? host : null
  const soFar = data ? soFarText(data) : ''
  const watchTitle = `${matchName || tr('Match', 'Mecz')}, ${date ? day(`${date}T12:00:00`) : ''}`
  // the straight trip is shown on its own – not again among the alternatives
  // landing airports to choose from (nearest the stadium first); none chosen = all; a new search shows all again
  const [onlyTo, setOnlyTo] = useState<string[]>([])
  const [onlyKey, setOnlyKey] = useState(key)
  if (onlyKey !== key) { setOnlyKey(key); setOnlyTo([]) }
  const landing = (data?.near ?? []).map(n => n.airport).filter(a => (data!.backOnly ? data!.back : data!.there).some(j => j.near.iata === a.iata))
  const shown = (iata: string) => onlyTo.length === 0 || onlyTo.includes(iata)
  const toggleTo = (iata: string) => setOnlyTo(l => (l.includes(iata) ? l.filter(x => x !== iata) : [...l, iata]))
  const alt = (s && s.back ? trips.filter(t => !(sameJ(t.out, s.out) && sameJ(t.back, s.back!))) : trips).filter(t => shown(t.out.near.iata))
  const optionsText = [
    backOnly || (before === 0 ? tr('on match day', 'w dniu meczu') : before === 1 ? tr('from the day before', 'od dnia przed') : tr('up to 2 days before', 'do 2 dni przed')),
    oneWay ? tr('one way', 'w jedną stronę') : after === '0' ? tr('back the same night', 'powrót tej samej nocy') : tr(`back ${after.includes('-') ? after.replace('-', '–') : `up to ${after}`} day${after === '1' ? '' : 's'} after`, `powrót ${after.includes('-') ? `${after.replace('-', '–')} dni` : `do ${after} ${after === '1' ? 'dnia' : 'dni'}`} po`),
    `${tr('airports up to', 'lotniska do')} ${radius} km`, changes && tr('with one change', 'z przesiadką'),
  ].filter(x => typeof x === 'string').join(', ')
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
      <p className="lead">{tr('Flights that land before kickoff, and the way home after the match. We show flight prices only – you book the match ticket and the hotel separately.', 'Znajdź lot, którym zdążysz na mecz, i powrót po meczu. Pokazujemy tylko ceny lotów, a bilet na mecz i nocleg kupujesz osobno.')}</p>
      {mode === 'team' && !date && hot.length > 0 && <HotMatches list={hot} out={out} onPick={pickHot} />}

      <div className="chips" role="group" aria-label={tr('The match', 'Mecz')}>
        <button type="button" className="chip" aria-pressed={mode === 'team'} onClick={() => setMode('team')}><Ball size={15} /> {tr('Pick a team', 'Wybierz drużynę')}</button>
        <button type="button" className="chip" aria-pressed={mode === 'place'} onClick={() => setMode('place')}><Pin size={15} /> {tr('Any city', 'Dowolne miasto')}</button>
      </div>

      {mode === 'team' && <TeamSearch teams={teams} onPick={x => { setTeamCc(x.country); setTeamId(x.id); setSharedVenue(null); setDate(''); setOnce(fresh) }} />}
      <div className="search-row">
        {mode === 'team' ? (
          <>
            <label className="field"><span>{tr('Country', 'Kraj')}</span>
              <select value={cc} onChange={e => { setTeamCc(e.target.value); setTeamId(''); setSharedVenue(null); setDate(''); setOnce(fresh) }} aria-label={tr('Team country', 'Kraj drużyny')} disabled={teams.length === 0}>
                {teams.length === 0 && <option value="">{tr('Loading…', 'Wczytuję…')}</option>}
                {countries.map(c => <option key={c} value={c}>{teamCountry(c)}</option>)}
              </select>
            </label>
            <label className="field"><span><Ball size={16} /> {tr('Team', 'Drużyna')}</span>
              <select value={teamId} onChange={e => { setTeamId(e.target.value); setSharedVenue(null); setOnce(fresh) }} aria-label={tr('Team', 'Drużyna')}>
                <option value="">{tr('Pick a team…', 'Wybierz drużynę…')}</option>
                {inCountry.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}
              </select>
            </label>
          </>
        ) : (
          <AirportPicker label={tr('Match in (city)', 'Mecz w mieście')} value={place} onChange={setPlace} placeholder={tr('e.g. Sarajevo, Valencia', 'np. Sarajewo, Walencja')} cities={false} />
        )}
        <PlacePicker label={backOnly ? tr('Fly back to', 'Powrót do') : tr('Fly out of', 'Wylot z')} value={out.kind === 'same' ? { kind: 'country', cc: HOME.cc } : out} onChange={setOut}
          countries={homeCountries} home={origin.airport} />
        {venue && date && <ShareButton title={`${tr('Flights to', 'Loty na')} ${venue.name}`} url={() => shareUrl(origin, { tab: 'match', match: {
          mode, team: mode === 'team' ? team?.id : undefined, teamCc: mode === 'team' ? cc : undefined, place: mode === 'place' ? place?.airport : undefined,
          venue, date, kick, out, back, oneWay, backOnly, travellers, radius, before, after, changes,
        } })} />}
        <details className="more-options">
          <summary><Filter size={16} /> {tr('More options', 'Więcej opcji')} <span className="muted">{optionsText}</span></summary>
          <div className="more-fields">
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
          </div>
        </details>
      </div>

      {mode === 'team' && team && (
        <section className="card" aria-label={tr('Fixtures', 'Terminarz')}>
          <h3><Flag code={flagCode(team.country)} /> {team.name} <small className="muted">· {team.league} · {team.venue ?? '—'}{team.city ? `, ${team.city}` : ''}</small></h3>
          {fixtures === null && <p className="loading">{tr(`Looking for ${team.name}'s matches…`, `Szukam meczów: ${team.name}…`)}</p>}
          {fixtures?.length === 0 && <p className="muted">{tr(`No matches announced yet – the league may be on a break. Know the date? Type the match day and kickoff below (the stadium is ${team.venue ?? `${team.name}'s ground`}).`, `Nie ma jeszcze zapowiedzianych meczów – liga może mieć przerwę. Znasz termin? Wpisz poniżej dzień i godzinę meczu (stadion: ${team.venue ?? team.name}).`)}</p>}
          {fixtures && fixtures.length > 0 && (
            <ul className="fixtures">
              {fixtures.slice(0, 12).filter(f => !fixture || allFixtures || f === fixture).map(f => (
                <li key={f.kickoffUtc + f.home}>
                  <button type="button" className="fixture" aria-pressed={fixture === f} onClick={() => { setOnce(fresh); setAllFixtures(false); pick(f) }}>
                    <b>{dayYear(f.kickoffLocal)}{f.kickoffKnown ? `, ${hm(f.kickoffLocal)}` : ''}</b>
                    <span>{f.home} – {f.away}</span>
                    <small className="muted">{f.competition}{f.venue ? ` · ${ground(f)}` : ''}{f.kickoffKnown ? '' : tr(' · time not set yet', ' · godzina jeszcze nieustalona')}</small>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {fixture && !allFixtures && fixtures && fixtures.length > 1 && <button type="button" className="btn more-rows" onClick={() => setAllFixtures(true)}>{tr('Other matches', 'Inne mecze')} ({Math.min(fixtures.length, 12) - 1}) ↓</button>}
          {fixture && !fixture.homeTeam && <p className="note">{tr(`We don't know where ${fixture.home} plays – switch to “Any city” and pick the city of the match.`, `Nie wiemy, gdzie gra ${fixture.home} – przełącz na „Dowolne miasto” i wybierz miasto meczu.`)}</p>}
          {fixture && !fixture.kickoffKnown && <p className="note">{tr("The kickoff time is not set yet – 20:00 is assumed, change it below when it's known.", 'Godzina meczu nie jest jeszcze ustalona – przyjmujemy 20:00, zmień ją poniżej, gdy będzie znana.')}</p>}
        </section>
      )}

      {(mode === 'place' ? !!place : !!team) && (
        <details className="own-date" open={mode === 'place' || fixtures?.length === 0 || (!!date && !fixture) || (!!fixture && !fixture.kickoffKnown)}>
          <summary>{mode === 'place' ? tr('Match day and time', 'Dzień i godzina meczu') : tr('Is the match not on the list?', 'Nie ma meczu na liście?')}</summary>
          <div className="search-row">
        <label className="field"><span>{tr('Match day', 'Dzień meczu')}</span>
          <input type="date" value={date} min={isoDate(today())} onChange={e => { setDate(e.target.value); setFixture(null) }} aria-label={tr('Match day', 'Dzień meczu')} />
        </label>
        <label className="field"><span><Clock size={16} /> {tr('Kickoff (local)', 'Początek (czas lokalny)')}</span>
          <input type="time" value={kick} onChange={e => setKick(e.target.value)} aria-label={tr('Kickoff', 'Początek meczu')} />
        </label>
          </div>
        </details>
      )}

      {teamsError && mode === 'team' && (
        <p className="error">{tr("Couldn't load the list of clubs.", 'Nie udało się wczytać listy klubów.')} <button type="button" className="btn" onClick={() => { setTeamsError(false); setRetry(r => r + 1) }}>{tr('Try again', 'Spróbuj ponownie')}</button></p>
      )}
      {!venue && <p className="muted">{mode === 'team' ? tr('Pick a team – then one of its matches, or type the day and kickoff.', 'Wybierz drużynę – potem jeden z jej meczów albo wpisz dzień i godzinę.') : tr('Pick the city of the match.', 'Wybierz miasto meczu.')}</p>}
      {venue && !date && <p className="muted">{mode === 'place' || fixtures?.length === 0 ? tr('Type the match day.', 'Wpisz dzień meczu.') : tr('Pick one of the matches above or type the match day.', 'Wybierz jeden z meczów powyżej albo wpisz dzień meczu.')}</p>}
      <div id="match-results" />
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">{backOnly ? <>{tr('Looking for flights back to', 'Szukam lotów powrotnych do:')} {fromLabel}…</> : <>{tr('Looking for flights from', 'Szukam lotów – wylot:')} {fromLabel}{tr(' to ', ', stadion: ')}{venue?.name}…</>}</p>}
      {data && q && venue && (
        <>
          <h2 className="match-title">{matchName}</h2>
          <p className="summary">
            <b>{longDay(data.kickoffLocal)} {data.kickoffLocal.slice(0, 4)}, {hm(data.kickoffLocal)}</b> {tr('local time', 'czasu lokalnego')}{placeName !== matchName ? ` · ${placeName}` : ''}{matchCity ? `, ${matchCity}` : ''} · {backOnly ? tr('flying back to', 'powrót do:') : tr('flying from', 'wylot:')} {fromLabel}
            {ticketSite && <><br />🎟️ {tr('Match tickets:', 'Bilety na mecz:')} <a href={ticketSite.site!} target="_blank" rel="noreferrer">{tr(`${ticketSite.name} official site`, `oficjalna strona klubu ${ticketSite.name}`)} <External size={12} /></a></>}
          </p>
          <Found data={data} best={cities.find(x => leave.length === 0 || leave.includes(x.key)) ?? null} />
          {data.pending > 0 && <Checking left={data.pending} />}
          {data.pending === 0 && !data.backOnly && data.there.length === 0 && before < 2 && (
            <p className="note">{before === 0 ? tr('No flight on match day gets there in time.', 'Żaden lot w dniu meczu nie zdąży.') : tr('No flight in time on these days.', 'Żaden lot w te dni nie zdąży.')} <button type="button" className="btn" onClick={() => setBefore(String(before + 1))}>{tr('Leave a day earlier', 'Wyleć dzień wcześniej')}</button></p>
          )}
          <div className={s && cities.length > 1 ? 'best-grid' : ''}>
          {s && (
            <section id="match-straight" aria-label={tr('Best option', 'Najlepsza opcja')}>
              <h2 className="section-title">{tr('Best option', 'Najlepsza opcja')} <small className="muted">· {nearest ? tr('the airport nearest the stadium', 'lotnisko najbliżej stadionu') : tr('direct, near the stadium', 'bez przesiadki, blisko stadionu')}</small></h2>
              <ul className="cards">
                <Pass tone="good best" label={tr('Best option', 'Najlepsza opcja')}
                  main={<>
                    <div className="pass-head"><span>{tr('From', 'Wylot:')} {s.out.legs[0].from.city}</span><span className="muted">{tr('direct', 'bez przesiadki')} · {s.out.km} {tr('km from the stadium', 'km od stadionu')}</span></div>
                    <PassRoute from={s.out.legs[0].from} to={s.out.near} />
                    <JourneyLegs j={s.out} icon={<TakeOff size={16} />} book />
                    {s.back && <JourneyLegs j={s.back} icon={<Landing size={16} />} book />}
                    <OtherAirport out={s.out} back={s.back} />
                    {!data.oneWay && !s.back && <p className="small muted">{tr('No flight back on these days.', 'Brak lotu powrotnego w te dni.')}</p>}
                    {!data.oneWay && s.back && !s.backStraight && data.pending === 0 && <p className="small muted">{tr(`Nothing flies straight back from ${s.out.near.city} on these days – this is the cheapest way back.`, `W te dni nic nie leci prosto z powrotem z miasta ${s.out.near.city} – to najtańszy powrót.`)}</p>}
                    <p className="watch-line"><WatchStar small fares={[...s.out.legs, ...(s.back?.legs ?? [])]} title={watchTitle} /></p>
                    {s.stay && <StayLine s={s.stay} back={s.back} travellers={travellers} />}
                  </>}
                  stub={<><small className="stub-k">{data.oneWay || !s.back ? tr('One way', 'W jedną stronę') : tr('Total return fare', 'Łącznie w obie strony')}</small><b className="price-big">{pln(s.totalPln)}</b><FlightsOnly /></>} />
              </ul>
            </section>
          )}

          {cities.length > 1 && (
            <div className="field land-filter" role="group" aria-label={data.backOnly ? tr('Coming back to', 'Powrót do miasta') : tr('Leaving from', 'Wylot z miasta')}>
              <span>{data.backOnly ? <><Landing size={16} /> {tr('Coming back to', 'Powrót do miasta')}</> : <><TakeOff size={16} /> {tr('Leaving from', 'Wylot z miasta')}</>}{!data.backOnly && !data.oneWay && <> · {tr('there and back', 'tam i z powrotem')}</>}</span>
              <div className={`chips wrap ${manyCities && !allCities ? 'few' : ''}`}>
                <button type="button" className="chip" aria-pressed={leave.length === 0} onClick={() => setLeave('')}>{tr('All cities', 'Wszystkie miasta')}</button>
                {cities.map((x, i) => <button key={x.key} type="button" className={`chip ${i >= 3 && !leave.includes(x.key) ? 'rest' : ''}`} aria-pressed={leave.includes(x.key)} onClick={() => toggleLeave(x.key)}>{x.city} <small>{tr('from', 'od')} {pln(x.pln)}</small></button>)}
                {manyCities && <button type="button" className="chip ghost more-cities" aria-expanded={allCities} onClick={() => setAllCities(!allCities)}>{allCities ? tr('Fewer', 'Mniej') : tr(`${hiddenCities} more`, `Więcej (${hiddenCities})`)} {allCities ? '▴' : '▾'}</button>}
              </div>
            </div>
          )}
          </div>

          <div className="match-controls">
          <label className="field sort-field"><span>{tr('Sort by', 'Sortuj wg')}</span>
            <select value={sortText} onChange={e => setSort(e.target.value)} aria-label={tr('Sort by', 'Sortuj wg')}>
              <option value="price">{tr('Price – cheapest first', 'Cena – najtańsze najpierw')}</option><option value="distance">{tr('Distance – airport nearest the stadium first', 'Odległość – lotnisko najbliżej stadionu najpierw')}</option><option value="time">{tr('Departure – earliest first', 'Godzina wylotu – najwcześniejsze najpierw')}</option>
            </select>
          </label>
          {!data.backOnly && <label className="field sort-field"><span><Bed size={16} /> {tr('Hotel for', 'Hotel dla')}</span>
            <select value={travellers} onChange={e => setPeople(e.target.value)} aria-label={tr('Hotel for', 'Hotel dla')}>
              {[1, 2, 3, 4, 5, 6].map(n => <option key={n} value={n}>{people(n)}</option>)}
            </select>
          </label>}
          </div>
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}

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
              <h2 className="section-title">{byKm ? tr('There and back – the nearest airport first', 'Tam i z powrotem – od najbliższego lotniska') : byTime ? tr('There and back – the earliest departure first', 'Tam i z powrotem – od najwcześniejszego wylotu') : s ? tr(`Other options – cheapest${soFar} there and back`, `Inne opcje – najtaniej${soFar} tam i z powrotem`) : tr(`Cheapest${soFar} there and back`, `Najtaniej${soFar} tam i z powrotem`)}</h2>
              <ul className="cards">
                {alt.map(t => (
                  <Pass key={`${journeyKey(t.out)}/${journeyKey(t.back)}`} tone="trip" label={`${tr('From', 'Wylot:')} ${t.out.legs[0].from.city}`}
                    main={<>
                      <div className="pass-head"><span>{tr('From', 'Wylot:')} {t.out.legs[0].from.city}</span><span className="muted">{tr('to', 'przylot:')} {t.out.near.city} ({t.out.km} {tr('km from the stadium', 'km od stadionu')}) · {tr('back from', 'powrót:')} {t.back.near.city}{t.back.legs.at(-1)!.to.city !== t.out.legs[0].from.city ? (pl ? ` → ${t.back.legs.at(-1)!.to.city}` : ` to ${t.back.legs.at(-1)!.to.city}`) : ''}</span></div>
                      <PassRoute from={t.out.legs[0].from} to={t.out.near} />
                      <JourneyLegs j={t.out} icon={<TakeOff size={16} />} />
                      <JourneyLegs j={t.back} icon={<Landing size={16} />} />
                      <OtherAirport out={t.out} back={t.back} />
                      {t.stay && <StayLine s={t.stay} back={t.back} travellers={travellers} />}
                    </>}
                    stub={<><small className="stub-k">{tr('Total return fare', 'Łącznie w obie strony')}</small><b className="price-big">{pln(t.totalPln)}</b><FlightsOnly />
                      <WatchStar fares={[...t.out.legs, ...t.back.legs]} title={watchTitle} small /></>} />
                ))}
              </ul>
            </section>
          )}

          {!data.backOnly && <JourneyList id="match-there" watch={`${watchTitle} – ${tr('there', 'tam')}`} title={tr('Getting there – landing in time', 'Dolot – lądowanie na czas')} list={sortJ(data.there.filter(j => shown(j.near.iata)))} empty={data.pending > 0 ? tr('Still checking…', 'Jeszcze sprawdzam…') : tr('No flight lands in time – try a bigger radius, one change, or flying from the whole country.', 'Żaden lot nie ląduje na czas – zwiększ promień, dodaj przesiadkę albo wylot z całego kraju.')} />}
          {!data.oneWay && <JourneyList id="match-back" watch={`${watchTitle} – ${tr('back', 'powrót')}`} title={tr('Getting back – after the match', 'Powrót – po meczu')} list={sortJ(data.backOnly ? data.back.filter(j => shown(j.near.iata)) : data.back)} empty={data.pending > 0 ? tr('Still checking…', 'Jeszcze sprawdzam…') : tr('No flight back on the days you picked.', 'Brak lotu powrotnego w wybrane dni.')} />}
          <section aria-label={tr('Airports near the stadium', 'Lotniska blisko stadionu')}>
            <h2 className="section-title">{tr('Airports near the stadium', 'Lotniska blisko stadionu')}</h2>
            <p className="small muted">{data.backOnly ? tr('After kickoff count 2 hours, then the way to the airport and 90 minutes there before the flight.', 'Od początku meczu liczymy 2 godziny, potem dojazd na lotnisko i 90 minut na miejscu przed lotem.') : tr('Bus or train from each airport to the stadium. Land at least 1 hour + 1 minute per km before kickoff – the time to get to the stadium.', 'Wyląduj co najmniej 1 godzinę + 1 minutę na każdy km przed meczem – to czas na dojazd na stadion.')}</p>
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

          {!data.changes && <p className="small muted">{tr('Showing direct flights. Tick “Also with one change” in More options for connections at a hub on separate tickets.', 'Pokazujemy loty bezpośrednie. Zaznacz „Także z jedną przesiadką” w „Więcej opcji”, żeby zobaczyć połączenia przez inne lotnisko na osobnych biletach.')}</p>}
        </>
      )}
    </>
  )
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

/** A first search on a route can take a while: after a few seconds the page says so, instead of looking stuck. */
function SlowNote() {
  const [slow, setSlow] = useState(false)
  useEffect(() => { const id = setTimeout(() => setSlow(true), 6000); return () => clearTimeout(id) }, [])
  return slow ? <><br /><small>{tr('The first search on this route takes longer, sometimes about 2 minutes. Flights are added as they come, and the next search will be quick.', 'Pierwsze szukanie na tej trasie trwa dłużej, czasem około 2 minut. Loty dopisują się na bieżąco, a następne szukanie będzie szybkie.')}</small></> : null
}

/** From here on the way to the stadium is a trip of its own – said next to the price, which does not include it. */
const FAR_KM = 100
const farText = (near: Airport, km: number) => tr(`${near.city || near.name} is ${km} km from the stadium – the way there is not in the price.`, `${near.city || near.name}: ${km} km do stadionu – dojazd nie jest wliczony w cenę.`)

/** Where the cheapest option of a city lands (or leaves from, on the way back only). */
const cheapestEnd = (d: MatchResult, c: CityPrice | null): Journey | null => {
  if (!c) return null
  const all = d.backOnly ? d.back.filter(j => j.legs.at(-1)!.to.cityKey === c.key)
    : d.oneWay ? d.there.filter(j => j.legs[0].from.cityKey === c.key)
    : d.trips.filter(x => x.out.legs[0].from.cityKey === c.key && Math.abs(x.totalPln - c.pln) < 0.01).map(x => x.out)
  return all.find(j => d.oneWay || d.backOnly ? Math.abs(j.pln - c.pln) < 0.01 : true) ?? null
}

/** While the airlines are still being asked, "cheapest" is only the cheapest so far. */
const soFarText = (d: MatchResult) => (d.pending > 0 ? tr(' so far', ' do tej pory') : '')

/** How much is still to be asked; the longest queue seen in this search is the whole. */
function Checking({ left }: { left: number }) {
  const [all, setAll] = useState(left)
  if (left > all) setAll(left)
  return (
    <div className="progress" role="status">
      <Hourglass size={16} />
      <div>
        {tr(`Checking the airlines – ${left} left. Cheaper flights may still appear.`, `Sprawdzam linie lotnicze – zostało ${left}. Mogą się jeszcze pojawić tańsze loty.`)}
        <SlowNote />
        <progress max={all} value={all - left} aria-label={tr('Timetables checked', 'Sprawdzone rozkłady')} />
      </div>
    </div>
  )
}

/** What was found, in one sentence, and the jumps to the lists. */
function Found({ data, best }: { data: MatchResult; best: CityPrice | null }) {
  const go = (id: string) => document.getElementById(id)?.scrollIntoView({ behavior: 'smooth', block: 'start' })
  const there = data.there.length, back = data.back.length
  const end = cheapestEnd(data, best)
  if (data.backOnly && !back) return data.pending > 0 ? null : <p className="found found-none">{tr('No flight back on the days you picked – see the tips below.', 'Brak lotu powrotnego w wybrane dni – zobacz podpowiedzi niżej.')}</p>
  if (!there && !data.backOnly) return data.pending > 0 ? null : <p className="found found-none">{tr('No flight lands in time – see the tips below.', 'Żaden lot nie ląduje na czas – zobacz podpowiedzi niżej.')}</p>
  const what = data.oneWay ? tr('one way', 'w jedną stronę') : data.backOnly ? tr('for the way back', 'za powrót') : tr('there and back', 'tam i z powrotem')
  return (
    <div className="found" role="status">
      <p>{best
        ? <>{tr(`Cheapest${soFarText(data)}:`, `Najtaniej${soFarText(data)}:`)} <b>{best.city}, {pln(best.pln)}</b> {what}</>
        : tr('There are flights in time, but no way back on these days.', 'Są loty na czas, ale brak powrotu w te dni.')}</p>
      {end && end.km >= FAR_KM && <p className="small muted">{farText(end.near, end.km)}</p>}
      <div className="found-go">
        {!data.backOnly && <button type="button" className="btn" onClick={() => go('match-there')}>{tr(`Flights there (${there}) ↓`, `Loty tam (${there}) ↓`)}</button>}
        {!data.oneWay && back > 0 && <button type="button" className="btn" onClick={() => go('match-back')}>{tr(`Flights back (${back}) ↓`, `Loty powrotne (${back}) ↓`)}</button>}
      </div>
    </div>
  )
}

/** The way back starts elsewhere than the landing – easy to miss, so it is said out loud. */
function OtherAirport({ out, back }: { out: Journey; back: Journey | null }) {
  if (!back) return null
  const left = out.legs[0].from, home = back.legs.at(-1)!.to
  return <>
    {back.near.iata !== out.near.iata && <p className="other-airport">⚠️ {tr('The way back is from another airport:', 'Powrót z innego lotniska:')} <b>{placeText(back.near)}</b></p>}
    <OtherHome left={left} home={home} />
  </>
}

/** A few big matches as two-day trips, each with its price: found earlier today by somebody else's search, or looked up now, one match after another. */
function HotMatches({ list, out, onPick }: { list: Fixture[]; out: Side; onPick: (f: Fixture) => void }) {
  const [found, setFound] = useState<Record<string, CityPrice | null>>({})
  const id = (f: Fixture) => `${f.kickoffUtc}|${f.home}|${JSON.stringify(out)}`
  const next = list.find(f => !(f.fromPln != null && out.kind === 'country') && !(id(f) in found))
  const h = next?.homeTeam
  const { data, error } = usePolling(next && h ? id(next) : null, () => api.match({
    lat: h!.lat, lon: h!.lon, country: h!.country.split('-')[0], kickoff: next!.kickoffLocal.slice(0, 16), out, back: { kind: 'same' }, radius: 250, changes: false, before: 0, after: '1', oneWay: false, backOnly: false, travellers: 1,
  }))
  const nextId = next ? id(next) : ''
  useEffect(() => {
    if (nextId && (error || data?.pending === 0)) setFound(x => ({ ...x, [nextId]: data?.cities?.[0] ?? null }))
    // eslint-disable-next-line react-hooks/exhaustive-deps -- a new answer belongs to the match asked about
  }, [data, error])
  const price = (f: Fixture) => {
    const now = found[id(f)]
    if (now) return <><b>{tr('from', 'od')} {pln(now.pln)}</b> · {now.city} <small className="muted">{tr('checked just now', 'sprawdzone teraz')}</small></>
    if (f.fromPln != null && out.kind === 'country') return <><b>{tr('from', 'od')} {pln(f.fromPln)}</b> · {f.fromCity} <small className="muted">{tr('price at', 'cena z')} {clock(f.checkedAtUtc!)}</small></>
    return id(f) in found ? <small className="muted">{tr('no two-day trip in time', 'brak lotów na dwa dni')}</small> : <small className="muted">{tr('checking the price…', 'sprawdzam cenę…')}</small>
  }
  return (
    <section className="hot" aria-label={tr('Hot matches', 'Gorące mecze')}>
      <h3>🔥 {tr('Big matches as a 2-day trip', 'Hity na wyjazd dwudniowy')}</h3>
      <p className="small muted">{tr('Fly out on match day, home the day after – from', 'Wylot w dniu meczu, powrót dzień po – wylot:')} {sideText(out)}</p>
      <ul>
        {[...list].sort((a, b) => Number(found[id(a)] === null) - Number(found[id(b)] === null)).map(f => (
          <li key={f.kickoffUtc + f.home}>
            <button type="button" className="hot-match" onClick={() => onPick(f)}>
              <small><Flag code={flagCode(f.homeTeam!.country)} /> {f.competition}</small>
              <b>{f.home} – {f.away}</b>
              <span>{day(f.kickoffLocal)}, {hm(f.kickoffLocal)}{f.homeTeam!.city ? ` · ${f.homeTeam!.city}` : ''}</span>
              <span className="hot-price">{price(f)}</span>
              <em>{tr('See flights', 'Zobacz loty')} →</em>
            </button>
          </li>
        ))}
      </ul>
    </section>
  )
}
/** The visitor's own clock ("14:00"). */
const clock = (utc: string) => { const d = new Date(utc.endsWith('Z') ? utc : `${utc}Z`); return `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}` }

/** Off the plane and out of the airport to the stop. */
const GET_OUT = 30 * 60_000
const isoHm = (d: Date) => `${String(d.getHours()).padStart(2, '0')}:${String(d.getMinutes()).padStart(2, '0')}`

/** One name of the San Siro on the page: the one the home club's fans use. */
const ground = (f: Fixture) => (/meazza|san siro/i.test(f.venue) && f.homeTeam?.venue ? f.homeTeam.venue : f.venue)

function NearCard({ n, q }: { n: NearAirport; q: MatchQuery }) {
  const [transit, setTransit] = useState<TransitInfo | null | undefined>(undefined)
  useEffect(() => {
    let stop = false
    setTransit(undefined)
    api.transit(n.airport.iata, q).then(t => { if (!stop) setTransit(t) }).catch(() => { if (!stop) setTransit(null) })
    return () => { stop = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [n.airport.iata, q.lat, q.lon, q.kickoff])
  // the last connection in time may leave before the latest landing (Linate: land by 19:33, the bus leaves at 18:34) – then it needs an earlier flight
  const catchBy = transit && Date.parse(transit.departLocal) - GET_OUT < Date.parse(n.landBy) ? isoHm(new Date(Date.parse(transit.departLocal) - GET_OUT)) : ''
  return (
    <li className="near">
      <Flag code={n.airport.country} />
      <div>
        <b>{n.airport.city} ({n.airport.iata})</b> <span className="muted">· {n.km} km · {q.backOnly ? <>{tr('fly back from', 'wylot najwcześniej')} <b>{day(n.leaveFrom)} {hm(n.leaveFrom)}</b></> : <>{tr('land by', 'wyląduj do')} <b>{day(n.landBy)} {hm(n.landBy)}</b></>}</span>
        <div className="small">
          {transit === undefined && <span className="muted">{tr('Checking buses and trains…', 'Sprawdzam autobusy i pociągi…')}</span>}
          {transit === null && (n.link ? <span>🚆 {n.link}</span> : <span className="muted">{tr('Not in the free timetables – see how to get there on the map.', 'Brak w darmowych rozkładach – sprawdź dojazd na mapie.')}</span>)}
          {transit && <span>{transit.lines.some(l => /bus|coach|autokar/i.test(l)) ? '🚌' : '🚆'} {transit.lines.join(' → ')} · <b>{minutes(transit.minutes)}</b>{transit.changes > 0 ? `, ${transit.changes} ${pl ? plural(transit.changes, 'przesiadka', 'przesiadki', 'przesiadek') : `change${transit.changes > 1 ? 's' : ''}`}` : ''}
            {q.backOnly ? null : transit.typical ? <span className="muted"> {tr("(typical – today's timetable)", '(typowo – wg dzisiejszego rozkładu)')}</span> : <span className="muted"> · {tr('leaves', 'odjazd')} {day(transit.departLocal)} {hm(transit.departLocal)}, {tr('at the stadium', 'na miejscu')} {hm(transit.arriveLocal)}{catchBy ? tr(` – to catch it, land by about ${catchBy}`, ` – żeby na niego zdążyć, wyląduj do ok. ${catchBy}`) : ''}</span>}</span>}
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
      {s.last && <StayLine s={s.last} back={back} travellers={travellers} />}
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

function JourneyLegs({ j, icon, book }: { j: Journey; icon?: React.ReactNode; book?: boolean }) {
  return (
    <div className="journey">
      {j.legs.map((f, i) => (
        <div key={i} className="leg">
          {icon ?? (i === 0 ? <TakeOff size={16} /> : <Landing size={16} />)}
          <span>
            <b>{day(f.departure)} {time(f.departure)}</b> {placeText(f.from)} → {placeText(f.to)}{f.arrival ? `\u00a0${landed(f)}` : isWizz(f.airline) ? tr(' · landing time: see the airline’s site', ' · przylot: sprawdź na stronie linii') : ''}{f.flightNumber ? ` · ${f.flightNumber}` : ''}
            <br /><Airline f={f} />{j.legs.length > 1 && f.pln != null ? <> · {pln(f.pln)}</> : null}{book ? <><br /><a className="btn primary book" href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)} <External size={14} /></a></> : <> · <a href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)}</a></>}
            <br /><small className="muted">{f.source === 'Travelpayouts' ? <Source f={f} /> : <>{tr('price checked', 'cena sprawdzona')} {ago(f.fetchedAtUtc)}</>}</small>
            {i < j.legs.length - 1 && <><br /><small className="muted">↳ {change(f, j.legs[i + 1])}</small></>}
            <CompareLinks links={f.compare} />
          </span>
        </div>
      ))}
    </div>
  )
}

