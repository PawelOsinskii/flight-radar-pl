import { useEffect, useMemo, useRef, useState } from 'react'
import { AirportPicker } from './AirportPicker'
import { api } from './api'
import { Airline, CompareLinks, linkLabel } from './FareRow'
import { country, day, isoDate, longDay, pln, time, today } from './format'
import { Flag } from './Flag'
import { Pass, PassRoute } from './Pass'
import { parseSide, PlacePicker, sideText, type Side } from './Places'
import { useStored } from './Filters'
import { Ball, Calendar, Clock, External, Hourglass, Landing, Pin, TakeOff, Bed } from './icons'
import type { Fare, Fixture, Journey, MatchQuery, NearAirport, Origin, StayInfo, Team, TransitInfo } from './types'
import { usePolling } from './usePolling'
import { WatchStar } from './Watched'
import { ShareButton, shareUrl, type MatchShare, type Venue } from './share'

const NATIONS: Record<string, string> = { 'GB-ENG': 'England', 'GB-SCT': 'Scotland', 'GB-WLS': 'Wales', 'GB-NIR': 'Northern Ireland', XK: 'Kosovo' }
export const teamCountry = (code: string) => NATIONS[code] ?? country(code)
const flagCode = (code: string) => code
const hm = (iso: string) => iso.slice(11, 16)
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
    put('match-radius', String(initial.radius)); put('match-before', String(initial.before)); put('match-after', String(initial.after))
    put('match-trip', initial.oneWay ? 'oneway' : 'return'); put('match-travellers', String(initial.travellers))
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
  const [outText, setOutText] = useStored<string>('match-from', 'PL')
  const [backText, setBackText] = useStored<string>('match-back', '{"kind":"same"}')
  const out = parseSide(outText, { kind: 'country', cc: 'PL' })
  const back = parseSide(backText, { kind: 'same' })
  const setOut = (s: Side) => setOutText(JSON.stringify(s))
  const setBack = (s: Side) => setBackText(JSON.stringify(s))
  const [radiusText, setRadius] = useStored<string>('match-radius', '250')
  const radius = Number(radiusText) || 250
  const [beforeText, setBefore] = useStored<string>('match-before', '2')
  const before = Number(beforeText)
  const [afterText, setAfter] = useStored<string>('match-after', '1')
  const after = Number(afterText)
  const [changes, setChanges] = useState(initial?.changes ?? false)
  const setMode = (m: 'team' | 'place') => { setModeState(m); setSharedVenue(null) }
  const setPlace = (o: Origin) => { setPlaceState(o); setSharedVenue(null) }
  const [tripText, setTrip] = useStored<string>('match-trip', 'return')
  const oneWay = tripText === 'oneway'
  const [sortText, setSort] = useStored<string>('match-sort', 'price')
  const byKm = sortText === 'distance'
  const [peopleText, setPeople] = useStored<string>('match-travellers', '1')
  const travellers = Number(peopleText) || 1
  const [homeCountries, setHomeCountries] = useState<string[]>([])
  const [moreOpen, setMoreOpen] = useState(false)
  const [retry, setRetry] = useState(0)

  const [teamsError, setTeamsError] = useState(false)
  // the club list; tried again a few times (e.g. the server was just restarting)
  useEffect(() => {
    let stop = false
    const load = (left: number) => api.teams().then(t => { if (!stop) { setTeams(t); setTeamsError(false) } })
      .catch(() => { if (stop) return; if (left > 0) setTimeout(() => load(left - 1), 1500); else setTeamsError(true) })
    load(5)
    return () => { stop = true }
  }, [retry])
  useEffect(() => {
    api.listed().then(l => setHomeCountries([...new Set(l.map(a => a.country))].sort((a, b) => country(a).localeCompare(country(b), 'en')))).catch(() => {})
  }, [])

  const countries = useMemo(() => [...new Set(teams.map(t => t.country))].sort((a, b) => teamCountry(a).localeCompare(teamCountry(b), 'en')), [teams])
  const cc = countries.includes(teamCc) ? teamCc : countries.includes('IT') ? 'IT' : countries[0] ?? ''
  const inCountry = useMemo(() => teams.filter(t => t.country === cc).sort((a, b) => a.name.localeCompare(b.name, 'en')), [teams, cc])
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
      // a shared match: mark its fixture (same day, same stadium) in the list
      const v = sharedVenueRef.current
      if (v) setFixture(r.fixtures.find(f => f.kickoffLocal.slice(0, 10) === dateRef.current && f.homeTeam && Math.abs(f.homeTeam.lat - v.lat) < 0.01 && Math.abs(f.homeTeam.lon - v.lon) < 0.01) ?? null)
    }).catch(() => { if (!stop) setFixtures([]) })
    return () => { stop = true }
    // eslint-disable-next-line react-hooks/exhaustive-deps
  }, [team?.id])

  const pick = (f: Fixture) => {
    setFixture(f); setSharedVenue(null)
    setDate(f.kickoffLocal.slice(0, 10))
    setKick(f.kickoffKnown ? hm(f.kickoffLocal) : '20:00')
  }

  // the stadium: the home team's ground of the picked fixture, the picked club's ground, or any city
  const venue: Venue | null = sharedVenue ?? (mode === 'place'
    ? (place ? { lat: place.airport.lat, lon: place.airport.lon, country: place.airport.country, name: place.airport.city || place.airport.name } : null)
    : fixture ? (fixture.homeTeam ? { lat: fixture.homeTeam.lat, lon: fixture.homeTeam.lon, country: fixture.homeTeam.country, name: fixture.homeTeam.venue ?? fixture.venue } : null)
    : team ? { lat: team.lat, lon: team.lon, country: team.country, name: team.venue ?? team.name } : null)

  const q: MatchQuery | null = venue && date && kick
    ? { lat: venue.lat, lon: venue.lon, country: venue.country.split('-')[0], kickoff: `${date}T${kick}`, out, back, radius, changes, before, after, oneWay, travellers }
    : null
  const key = q ? JSON.stringify(q) : null
  const { data, error, loading } = usePolling(key, () => api.match(q!))
  // airports with flights there or back, and the 3 nearest; the rest folded away (their bus is asked only when opened)
  const used = new Set((data ? [...data.there, ...data.back] : []).map(j => j.near.iata))
  const mainNear = (data?.near ?? []).filter((n, i) => used.has(n.airport.iata) || i < 3)
  const otherNear = (data?.near ?? []).filter(n => !mainNear.includes(n))
  const fromLabel = sideText(out) + (oneWay ? ', one way' : back.kind === 'same' ? '' : `, back to ${sideText(back)}`)
  // price, or the distance of the airport from the stadium (then price)
  const sortJ = (l: Journey[]) => byKm ? [...l].sort((a, b) => a.km - b.km || a.pln - b.pln) : l
  const trips = data ? (byKm ? [...data.trips].sort((a, b) => a.out.km + a.back.km - b.out.km - b.back.km || a.totalPln - b.totalPln) : data.trips) : []
  const s = data?.straight
  const watchTitle = `${venue?.name ?? 'Match'}, ${date ? day(`${date}T12:00:00`) : ''}`
  // the straight trip is shown on its own – not again among the alternatives
  const alt = s && s.back ? trips.filter(t => !(sameJ(t.out, s.out) && sameJ(t.back, s.back!))) : trips

  return (
    <>
      <div className="chips" role="group" aria-label="The match">
        <button type="button" className="chip" aria-pressed={mode === 'team'} onClick={() => setMode('team')}><Ball size={15} /> Pick a team</button>
        <button type="button" className="chip" aria-pressed={mode === 'place'} onClick={() => setMode('place')}><Pin size={15} /> Any city</button>
      </div>

      <div className="search-row">
        {mode === 'team' ? (
          <>
            <label className="field"><span>Country</span>
              <select value={cc} onChange={e => { setTeamCc(e.target.value); setTeamId(''); setSharedVenue(null) }} aria-label="Team country" disabled={teams.length === 0}>
                {teams.length === 0 && <option value="">Loading…</option>}
                {countries.map(c => <option key={c} value={c}>{teamCountry(c)}</option>)}
              </select>
            </label>
            <label className="field"><span><Ball size={16} /> Team</span>
              <select value={teamId} onChange={e => { setTeamId(e.target.value); setSharedVenue(null) }} aria-label="Team">
                <option value="">Pick a team…</option>
                {inCountry.map(t => <option key={t.id} value={t.id}>{t.name}</option>)}
              </select>
            </label>
          </>
        ) : (
          <AirportPicker label="Match in (city)" value={place} onChange={setPlace} placeholder="e.g. Sarajevo, Valencia" cities={false} />
        )}
        <label className="field"><span>Match day</span>
          <input type="date" value={date} min={isoDate(today())} onChange={e => { setDate(e.target.value); setFixture(null) }} aria-label="Match day" />
        </label>
        <label className="field"><span><Clock size={16} /> Kickoff (local)</span>
          <input type="time" value={kick} onChange={e => setKick(e.target.value)} aria-label="Kickoff" />
        </label>
      </div>

      {mode === 'team' && team && (
        <section className="card" aria-label="Fixtures">
          <h3><Flag code={flagCode(team.country)} /> {team.name} <small className="muted">· {team.league} · {team.venue ?? '—'}{team.city ? `, ${team.city}` : ''}</small></h3>
          {fixtures === null && <p className="loading">Looking for {team.name}'s matches…</p>}
          {fixtures?.length === 0 && <p className="muted">No fixture list for this league – type the match day and kickoff above (the stadium is {team.venue ?? `${team.name}'s ground`}).</p>}
          {fixtures && fixtures.length > 0 && (
            <ul className="fixtures">
              {fixtures.slice(0, 12).map(f => (
                <li key={f.kickoffUtc + f.home}>
                  <button type="button" className="fixture" aria-pressed={fixture === f} onClick={() => pick(f)}>
                    <b>{day(f.kickoffLocal)}{f.kickoffKnown ? `, ${hm(f.kickoffLocal)}` : ''}</b>
                    <span>{f.home} – {f.away}</span>
                    <small className="muted">{f.competition}{f.venue ? ` · ${f.venue}` : ''}{f.kickoffKnown ? '' : ' · time not set yet'}</small>
                  </button>
                </li>
              ))}
            </ul>
          )}
          {fixture && !fixture.homeTeam && <p className="note">We don't know where {fixture.home} plays – switch to “Any city” and pick the city of the match.</p>}
          {fixture && !fixture.kickoffKnown && <p className="note">The kickoff time is not set yet – 20:00 is assumed, change it above when it's known.</p>}
        </section>
      )}

      <div className="search-row">
        <PlacePicker label="Fly out of" value={out.kind === 'same' ? { kind: 'country', cc: 'PL' } : out} onChange={setOut}
          countries={homeCountries} home={origin.airport} />
        <label className="field"><span><Landing size={16} /> Trip</span>
          <select value={tripText} onChange={e => setTrip(e.target.value)} aria-label="Trip">
            <option value="return">There and back</option><option value="oneway">One way – only there</option>
          </select>
        </label>
        {!oneWay && <PlacePicker label="Fly back to" value={back} onChange={setBack} countries={homeCountries} home={origin.airport} back />}
        <label className="field"><span><Pin size={16} /> Airports up to</span>
          <select value={radius} onChange={e => setRadius(e.target.value)} aria-label="Airports up to">
            <option value={100}>100 km from the stadium</option><option value={250}>250 km from the stadium</option><option value={500}>500 km from the stadium</option>
          </select>
        </label>
        <label className="field"><span><Calendar size={16} /> Leaving home</span>
          <select value={before} onChange={e => setBefore(e.target.value)} aria-label="Leaving home">
            <option value={0}>On match day</option><option value={1}>The day before or match day</option><option value={2}>Up to 2 days before</option>
          </select>
        </label>
        {!oneWay && <label className="field"><span><Landing size={16} /> Coming back</span>
          <select value={after} onChange={e => setAfter(e.target.value)} aria-label="Coming back">
            <option value={0}>The same night</option><option value={1}>Up to 1 day after</option><option value={2}>Up to 2 days after</option>
          </select>
        </label>}
        <label className="check"><input type="checkbox" checked={changes} onChange={e => setChanges(e.target.checked)} /> Also with one change</label>
        {venue && date && <ShareButton title={`Flights to ${venue.name}`} url={() => shareUrl(origin, { tab: 'match', match: {
          mode, team: mode === 'team' ? team?.id : undefined, teamCc: mode === 'team' ? cc : undefined, place: mode === 'place' ? place?.airport : undefined,
          venue, date, kick, out, back, oneWay, travellers, radius, before, after, changes,
        } })} />}
      </div>

      {teamsError && mode === 'team' && (
        <p className="error">Couldn't load the list of clubs. <button type="button" className="btn" onClick={() => { setTeamsError(false); setRetry(r => r + 1) }}>Try again</button></p>
      )}
      {!venue && <p className="muted">{mode === 'team' ? 'Pick a team – then one of its matches, or type the day and kickoff.' : 'Pick the city of the match.'}</p>}
      {venue && !date && <p className="muted">Pick one of the matches above or type the match day.</p>}
      {error && <p className="error">{error}</p>}
      {loading && <p className="loading">Looking for flights from {fromLabel} to {venue?.name}…</p>}
      {data && q && venue && (
        <>
          <p className="summary">
            Kickoff <b>{longDay(data.kickoffLocal)} {data.kickoffLocal.slice(0, 4)}, {hm(data.kickoffLocal)}</b> local time · {venue.name} · flying from {fromLabel}
          </p>
          <label className="field sort-field"><span>Sort by</span>
            <select value={sortText} onChange={e => setSort(e.target.value)} aria-label="Sort by">
              <option value="price">Price – cheapest first</option><option value="distance">Distance – airport nearest the stadium first</option>
            </select>
          </label>
          <label className="field sort-field"><span><Bed size={16} /> Hotel for</span>
            <select value={travellers} onChange={e => setPeople(e.target.value)} aria-label="Hotel for">
              {[1, 2, 3, 4, 5, 6].map(n => <option key={n} value={n}>{n} traveller{n > 1 ? 's' : ''}</option>)}
            </select>
          </label>
          {data.pending > 0 && <p className="progress" role="status"><Hourglass size={16} /> Checking Ryanair and Wizz Air timetables – {data.pending} left. Results fill in as they arrive.</p>}
          {data.notes.map(n => <p key={n} className="note">⚠️ {n}</p>)}

          <section aria-label="Airports near the stadium">
            <h2 className="section-title">Airports near the stadium</h2>
            <p className="small muted">Land at least 1 hour + 1 minute per km before kickoff – the time to get to the stadium.</p>
            <ul className="near-list">
              {mainNear.map(n => <NearCard key={n.airport.iata} n={n} q={q} />)}
            </ul>
            {otherNear.length > 0 && (
              <details className="unsure" onToggle={e => setMoreOpen((e.target as HTMLDetailsElement).open)}>
                <summary>{otherNear.length} more airport{otherNear.length > 1 ? 's' : ''} without flights from {sideText(out)} on these days</summary>
                {moreOpen && <ul className="near-list">{otherNear.map(n => <NearCard key={n.airport.iata} n={n} q={q} />)}</ul>}
              </details>
            )}
          </section>

          {s && (
            <section aria-label="Straight to the city">
              <h2 className="section-title">Straight to {s.out.near.city}</h2>
              <ul className="cards">
                <Pass tone="good" label={`Straight to ${s.out.near.city}`}
                  main={<>
                    <div className="pass-head"><span>From {s.out.legs[0].from.city}</span><span className="muted">no change · {s.out.km} km from the stadium</span></div>
                    <PassRoute from={s.out.legs[0].from} to={s.out.near} />
                    <JourneyLegs j={s.out} icon={<TakeOff size={16} />} />
                    {s.back && <JourneyLegs j={s.back} icon={<Landing size={16} />} />}
                    {!data.oneWay && !s.back && <p className="small muted">No flight back on these days.</p>}
                    {!data.oneWay && s.back && !s.backStraight && <p className="small muted">Nothing flies straight back from {s.out.near.city} on these days – this is the cheapest way back.</p>}
                    {s.stay && <StayLine s={s.stay} back={s.back} travellers={travellers} />}
                  </>}
                  stub={<><small className="stub-k">{data.oneWay || !s.back ? 'One way' : 'Return, total'}</small><b className="price-big">{pln(s.totalPln)}</b>
                    <WatchStar fares={[...s.out.legs, ...(s.back?.legs ?? [])]} title={watchTitle} /></>} />
              </ul>
            </section>
          )}

          {alt.length > 0 && (
            <section aria-label="Cheapest trips">
              <h2 className="section-title">{s ? 'Other options – cheapest there and back' : 'Cheapest there and back'}</h2>
              <ul className="cards">
                {alt.map(t => (
                  <Pass key={t.out.legs[0].from.iata + t.out.legs[0].departure} tone="trip" label={`From ${t.out.legs[0].from.city}`}
                    main={<>
                      <div className="pass-head"><span>From {t.out.legs[0].from.city}</span><span className="muted">to {t.out.near.city} · back from {t.back.near.city}{t.back.legs.at(-1)!.to.city !== t.out.legs[0].from.city ? ` to ${t.back.legs.at(-1)!.to.city}` : ''}</span></div>
                      <PassRoute from={t.out.legs[0].from} to={t.out.near} />
                      <JourneyLegs j={t.out} icon={<TakeOff size={16} />} />
                      <JourneyLegs j={t.back} icon={<Landing size={16} />} />
                      {t.stay && <StayLine s={t.stay} back={t.back} travellers={travellers} />}
                    </>}
                    stub={<><small className="stub-k">Return, total</small><b className="price-big">{pln(t.totalPln)}</b>
                      <WatchStar fares={[...t.out.legs, ...t.back.legs]} title={watchTitle} /></>} />
                ))}
              </ul>
            </section>
          )}

          <JourneyList watch={`${watchTitle} – there`} title="Getting there – landing in time" list={sortJ(data.there)} empty={data.pending > 0 ? 'Still checking…' : 'No flight lands in time – try a bigger radius, one change, or flying from the whole country.'} />
          {!data.oneWay && <JourneyList watch={`${watchTitle} – back`} title="Getting back – after the match" list={sortJ(data.back)} empty={data.pending > 0 ? 'Still checking…' : 'No flight back on the days you picked.'} />}
          {!data.changes && <p className="small muted">Showing direct flights. Tick “Also with one change” for connections at a hub on separate tickets.</p>}
        </>
      )}
    </>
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
        <b>{n.airport.city} ({n.airport.iata})</b> <span className="muted">· {n.km} km · land by <b>{day(n.landBy)} {hm(n.landBy)}</b></span>
        <div className="small">
          {transit === undefined && <span className="muted">Checking buses and trains…</span>}
          {transit === null && <span className="muted">No bus or train found in the free timetables – about {minutes(n.marginMinutes - 60)} by road.</span>}
          {transit && <span>🚌 {transit.lines.join(' → ')} · <b>{minutes(transit.minutes)}</b>{transit.changes > 0 ? `, ${transit.changes} change${transit.changes > 1 ? 's' : ''}` : ''}
            {transit.typical ? <span className="muted"> (typical – today's timetable)</span> : <span className="muted"> · leaves {hm(transit.departLocal)}</span>}</span>}
        </div>
      </div>
      <a className="btn" href={n.directions} target="_blank" rel="noreferrer">How to get there <External size={14} /></a>
    </li>
  )
}

function JourneyList({ title, list, empty, watch }: { title: string; list: Journey[]; empty: string; watch: string }) {
  return (
    <section aria-label={title}>
      <h2 className="section-title">{title}</h2>
      {list.length === 0 ? <p className="muted">{empty}</p> : (
        <ul className="fare-lines journeys">
          {list.map(j => (
            <li key={j.legs.map(l => l.flightNumber ?? l.from.iata + l.departure).join()} className="fare-line">
              <div><JourneyLegs j={j} /></div>
              <div className="fare-line-side"><b className="price">{pln(j.pln)}</b>{!j.direct && <small className="muted">2 tickets</small>}<WatchStar fares={j.legs} title={watch} /></div>
            </li>
          ))}
        </ul>
      )}
    </section>
  )
}

/** The night(s) of the trip: where and when, and a hotel search on Booking.com (no prices here – they change by the minute). */
function StayLine({ s, back, travellers }: { s: StayInfo; back: Journey | null; travellers: number }) {
  const d = (x: string) => day(`${x}T12:00:00`)
  return (
    <div className="stay" role="group" aria-label="Hotel">
      <p>
        <Bed size={16} /> <b>{s.nights} night{s.nights > 1 ? 's' : ''} in {s.city}</b> <span className="muted">· {d(s.checkIn)} → {d(s.checkOut)} · {travellers} traveller{travellers > 1 ? 's' : ''}</span>
      </p>
      {s.byTheAirport && back && <p className="small muted">Your flight back leaves {back.near.city} at {time(back.legs[0].departure)} – sleep there, close to the airport, and go after the match.</p>}
      {s.earlyFlight && <p className="small muted">The flight back is before 7:00 – you may prefer the night at the airport or the first bus to it instead of a hotel.</p>}
      <div className="stay-links">
        <a className="btn" href={s.booking} target="_blank" rel="noreferrer">Hotels on Booking.com <External size={14} /></a>
        <a className="btn" href={s.map} target="_blank" rel="noreferrer">Hotels on the map <External size={14} /></a>
      </div>
    </div>
  )
}

const sameJ = (a: Journey, b: Journey) => a.legs.map(l => l.from.iata + l.departure).join() === b.legs.map(l => l.from.iata + l.departure).join()

const change = (a: Fare, b: Fare) => {
  const h = (new Date(b.departure).getTime() - new Date(a.arrival ?? a.departure).getTime()) / 36e5
  return `change at ${a.to.city} (${a.to.iata}), about ${Math.round(h * 10) / 10} h – separate tickets, a delay is your risk`
}

function JourneyLegs({ j, icon }: { j: Journey; icon?: React.ReactNode }) {
  return (
    <div className="journey">
      {j.legs.map((f, i) => (
        <div key={i} className="leg">
          {icon ?? (i === 0 ? <TakeOff size={16} /> : <Landing size={16} />)}
          <span>
            <b>{day(f.departure)} {time(f.departure)}</b> {f.from.iata} → {f.to.iata} {f.arrival ? time(f.arrival) : ''}{f.flightNumber ? ` · ${f.flightNumber}` : ''}
            <br /><Airline f={f} />{j.legs.length > 1 && f.pln != null ? <> · {pln(f.pln)}</> : null} · <a href={f.link} target="_blank" rel="noreferrer">{linkLabel(f)}</a>
            {i < j.legs.length - 1 && <><br /><small className="muted">↳ {change(f, j.legs[i + 1])}</small></>}
            <CompareLinks links={f.compare} />
          </span>
        </div>
      ))}
    </div>
  )
}

