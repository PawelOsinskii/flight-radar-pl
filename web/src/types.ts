export type Airport = { iata: string; name: string; city: string; country: string; lat: number; lon: number }
export type AirlineRoute = { code: string; name: string; color: string; from: string; since: string | null }
export type Destination = { airport: Airport; km: number; airlines: AirlineRoute[] }
export type RoutesResult = { airports: Airport[]; destinations: Destination[]; notes: string[] }
export type Verdict = 'Unknown' | 'Great' | 'Good' | 'Typical' | 'Expensive'
export type Rating = { verdict: Verdict; cheaperThan: number; median: number | null; p25: number | null; p75: number | null; count: number }
export type Fare = {
  airline: string; airlineName: string; color: string; from: Airport; to: Airport; departure: string; arrival: string | null
  times: string[] | null; flightNumber: string | null; price: number; currency: string; pln: number | null; rating: Rating
  link: string; source: string; fetchedAtUtc: string
}
export type DayResult = { date: string; airports: Airport[]; fares: Fare[]; pending: number; notes: string[] }
export type Stats = { count: number; min: number; p25: number; median: number; p75: number; max: number }
export type MonthResult = {
  from: Airport; to: Airport; month: string; outbound: Fare[]; inbound: Fare[]
  outboundStats: Stats | null; inboundStats: Stats | null; pending: number; notes: string[]
}
export type WeekendWindow = { friday: string; saturday: string; sunday: string; monday: string }
export type Trip = { out: Fare; back: Fare; totalPln: number; hoursThere: number; returnLink: string }
export type WeekendResult = { weekend: WeekendWindow; airports: Airport[]; trips: Trip[]; pending: number; notes: string[] }
