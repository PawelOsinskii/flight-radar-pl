export type Airport = { iata: string; name: string; city: string; country: string; lat: number; lon: number; cityKey: string }
/** Where you fly from: a whole city (all its airports) or only one airport. */
export type Origin = { airport: Airport; only: boolean }
export type AirlineRoute = { code: string; name: string; color: string; from: string; since: string | null }
/** inMonth (only when a month is asked): yes – flies that month, no – no flight that month, unknown – other airlines not seen on Aviasales */
export type Destination = { airport: Airport; km: number; airlines: AirlineRoute[]; inMonth: 'yes' | 'no' | 'unknown' | null; fromPln: number | null }
export type RoutesResult = { airports: Airport[]; destinations: Destination[]; notes: string[]; month: string | null; pending: number }
export type Verdict = 'Unknown' | 'Great' | 'Good' | 'Typical' | 'Expensive'
export type Rating = { verdict: Verdict; cheaperThan: number; median: number | null; p25: number | null; p75: number | null; count: number }
export type Fare = {
  airline: string; airlineName: string; color: string; from: Airport; to: Airport; departure: string; arrival: string | null
  times: string[] | null; flightNumber: string | null; price: number; currency: string; pln: number | null; rating: Rating
  link: string; source: string; fetchedAtUtc: string
  /** live searches on Skyscanner, Google Flights and Aviasales – only for prices seen on Aviasales */
  compare: LinkItem[] | null
}
export type LinkItem = { name: string; url: string }
export type DayResult = { date: string; airports: Airport[]; fares: Fare[]; pending: number; notes: string[] }
export type Stats = { count: number; min: number; p25: number; median: number; p75: number; max: number }
export type MonthResult = {
  from: Airport; to: Airport; month: string; outbound: Fare[]; inbound: Fare[]
  outboundStats: Stats | null; inboundStats: Stats | null; pending: number; notes: string[]
  /** false – no airline we check flies this route directly; nextOutbound / nextInbound – the nearest flight when the month is empty */
  routeKnown: boolean; nextOutbound: string | null; nextInbound: string | null
}
/** Trip dates: out between outFrom and outTo, back between backFrom and backTo. */
export type TripWindow = { outFrom: string; outTo: string; backFrom: string; backTo: string }
/** pricedTogether – a return ticket seen on Aviasales, priced as a whole (the legs have no prices of their own) */
export type Trip = { out: Fare; back: Fare; totalPln: number; hoursThere: number; returnLink: string; pricedTogether: boolean; compare: LinkItem[] | null }
export type TripResult = { window: TripWindow; airports: Airport[]; trips: Trip[]; pending: number; notes: string[] }

/** "Fly to a match" */
export type Team = { id: string; name: string; country: string; league: string; venue: string | null; city: string | null; lat: number; lon: number; site?: string | null }
export type Fixture = {
  competition: string; kickoffUtc: string; kickoffLocal: string; kickoffKnown: boolean; home: string; away: string; venue: string
  homeTeam: Team | null; awayTeam: Team | null
  /** hot matches: the cheapest two-day trip found in the last day */
  fromPln?: number | null; fromCity?: string | null; checkedAtUtc?: string | null
}
export type NearAirport = { airport: Airport; km: number; marginMinutes: number; landBy: string; leaveFrom: string; directions: string; link: string | null }
export type Journey = { legs: Fare[]; near: Airport; km: number; pln: number; direct: boolean }
export type StayInfo = { checkIn: string; checkOut: string; nights: number; city: string; byTheAirport: boolean; earlyFlight: boolean; booking: string; map: string; last: StayInfo | null }
export type MatchTrip = { out: Journey; back: Journey; totalPln: number; stay: StayInfo | null }
export type StraightTrip = { out: Journey; back: Journey | null; backStraight: boolean; totalPln: number; stay: StayInfo | null }
export type MatchResult = {
  kickoffLocal: string; kickoffUtc: string; home: Airport[]; returnTo: Airport[]; sameCity: boolean; near: NearAirport[]; there: Journey[]; back: Journey[]; trips: MatchTrip[]; straights: StraightTrip[]; backOnly: boolean; oneWay: boolean
  changes: boolean; pending: number; notes: string[]; cities: CityPrice[] | null
}
/** The cheapest price from a city: there and back, unless the search is one way. */
export type CityPrice = { key: string; city: string; pln: number }
export type TransitInfo = { minutes: number; changes: number; lines: string[]; departLocal: string; arriveLocal: string; typical: boolean }
/** Where the match is and when: the stadium (a club's ground or any city) and the local kickoff "yyyy-mm-ddThh:mm". */
export type MatchQuery = { lat: number; lon: number; country: string; kickoff: string; out: import('./Places').Side; back: import('./Places').Side; radius: number; changes: boolean; before: number; after: string; oneWay: boolean; backOnly: boolean; travellers: number }

/** Cheapest to a country – changes allowed (Aviasales searches). */
export type FarCountry = { code: string; fromPln: number; cities: number }
export type FarFare = { airline: string; airlineName: string; color: string; from: Airport; to: Airport; departure: string; changes: number; minutes: number; pln: number; link: string; compare: { name: string; url: string }[] | null }
export type FarPlace = { airport: Airport; km: number; returnPln: number; returnChanges: number; returnOut: string; returnBack: string | null; fares: FarFare[]; searchLink: string }
export type FarResult = { countries: FarCountry[]; country: string | null; places: FarPlace[]; notes: string[]; month: string | null; pending: number }
