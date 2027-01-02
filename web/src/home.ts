/**
 * Where the visitor most likely flies from – only from what the browser says by itself (its time zone, then its language),
 * never from the location or the IP address. It is just the first choice: whatever is picked later is remembered.
 */
type Home = { cc: string; airport: string }

// country: the airport Explore starts from (a city with several counts as all of them), then the country's time zones
const HOMES: Record<string, [airport: string, ...zones: string[]]> = {
  PL: ['WAW', 'Europe/Warsaw'], DE: ['BER', 'Europe/Berlin', 'Europe/Busingen'], GB: ['STN', 'Europe/London', 'Europe/Belfast', 'Europe/Jersey', 'Europe/Guernsey', 'Europe/Isle_of_Man'],
  IE: ['DUB', 'Europe/Dublin'], FR: ['CDG', 'Europe/Paris', 'Europe/Monaco'], ES: ['MAD', 'Europe/Madrid', 'Atlantic/Canary', 'Africa/Ceuta', 'Europe/Andorra', 'Europe/Gibraltar'],
  PT: ['LIS', 'Europe/Lisbon', 'Atlantic/Madeira', 'Atlantic/Azores'], IT: ['FCO', 'Europe/Rome', 'Europe/San_Marino', 'Europe/Vatican'], NL: ['AMS', 'Europe/Amsterdam'],
  BE: ['BRU', 'Europe/Brussels'], LU: ['LUX', 'Europe/Luxembourg'], CH: ['ZRH', 'Europe/Zurich', 'Europe/Vaduz'], AT: ['VIE', 'Europe/Vienna'],
  CZ: ['PRG', 'Europe/Prague'], SK: ['BTS', 'Europe/Bratislava'], HU: ['BUD', 'Europe/Budapest'], SI: ['LJU', 'Europe/Ljubljana'], HR: ['ZAG', 'Europe/Zagreb'],
  BA: ['SJJ', 'Europe/Sarajevo'], RS: ['BEG', 'Europe/Belgrade'], ME: ['TGD', 'Europe/Podgorica'], MK: ['SKP', 'Europe/Skopje'], AL: ['TIA', 'Europe/Tirane'],
  GR: ['ATH', 'Europe/Athens'], CY: ['LCA', 'Asia/Nicosia', 'Europe/Nicosia', 'Asia/Famagusta'], MT: ['MLA', 'Europe/Malta'], BG: ['SOF', 'Europe/Sofia'], RO: ['OTP', 'Europe/Bucharest'],
  DK: ['CPH', 'Europe/Copenhagen'], SE: ['ARN', 'Europe/Stockholm'], NO: ['OSL', 'Europe/Oslo', 'Arctic/Longyearbyen'], FI: ['HEL', 'Europe/Helsinki', 'Europe/Mariehamn'],
  EE: ['TLL', 'Europe/Tallinn'], LV: ['RIX', 'Europe/Riga'], LT: ['VNO', 'Europe/Vilnius'], IS: ['KEF', 'Atlantic/Reykjavik'],
}

export function guessHome(zone = Intl.DateTimeFormat().resolvedOptions().timeZone, langs: readonly string[] = navigator.languages): Home {
  const home = (cc: string | undefined): Home | null => (cc && HOMES[cc] ? { cc, airport: HOMES[cc][0] } : null)
  const byZone = home(Object.keys(HOMES).find(cc => HOMES[cc].includes(zone)))
  // the language names a country only when it says so ("de-AT") – plain "en" is spoken everywhere
  const byLang = () => langs.map(l => home(/-([A-Z]{2})$/.exec(l)?.[1])).find(h => h)
  return byZone ?? byLang() ?? { cc: 'PL', airport: 'WAW' }
}

/** The airport a country starts from; null – not on the list. */
export const mainAirport = (cc: string): string | null => HOMES[cc]?.[0] ?? null

export const HOME = guessHome()
