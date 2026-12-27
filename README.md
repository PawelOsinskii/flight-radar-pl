# ✈️ Flight Radar

[![CI](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml/badge.svg)](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml)
[![Test report](https://img.shields.io/badge/Playwright-test%20report-45ba4b)](https://pawelosinskii.github.io/flight-radar-pl/)
![.NET 10](https://img.shields.io/badge/.NET-10-512bd4)
![React 19](https://img.shields.io/badge/React-19-61dafb)
![PostgreSQL](https://img.shields.io/badge/PostgreSQL-Neon-336791)
![Cloud Run](https://img.shields.io/badge/Google-Cloud%20Run-4285f4)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Where can I fly from here – and is this a good price?**

Flight Radar is a deal finder for **cheap direct flights** in Europe. Pick a city or one airport and see every place you can
fly to directly, everything that departs on a given day, the cheapest weekend trips, a month of prices for a route – or how to
**get to a football match** anywhere in Europe and land before kickoff. Every price is compared with the history of prices on
that route, so you know at a glance whether it's a deal or whether you would overpay. You always book on the airline's own site:
the app opens a ready search there.

English and Polish · built for a phone · light and dark mode · no account needed.

![Every direct destination from Warsaw on a map](docs/screenshots/routes.png)

## Highlights

- 🧭 **Explore** – every direct destination from a city on a map or as tiles, by month, continent, country and airline.
- ⚽ **Fly to a match** – ~900 clubs of all European top divisions with their stadiums and fixtures: airports near the stadium in
  any country, by when you must land, the bus from the airport, flights from your whole country, connections with one change
  and where to sleep.
- 💸 **Is it a good price?** – each fare is rated against the route's price history: *great*, *good*, *typical*, *expensive*.
- 📅 **One day · 🧳 Trip · 🔎 Route prices** – all flights on a date, out-and-back pairs on any dates, a month-long price calendar.
- ⭐ **Watched prices** – follow a flight or a whole trip and see when it gets cheaper; kept in the browser, no account.
- 🔗 **Share a search** – one link opens the same search for a friend, with fresh prices.

## Screenshots

| Fly to a match – Inter vs Juventus | One day – rated prices |
|---|---|
| ![Airports near San Siro, the flight straight to Bergamo, the hotel nights and flights landing in time](docs/screenshots/match.png) | ![Flights from Warsaw on Saturday 16 January, best deals first](docs/screenshots/day.png) |
| **Trip – a weekend away** | **Route prices – a month at a glance** |
| ![Return trips for the weekend of 15–18 January](docs/screenshots/trip.png) | ![Warsaw → Barcelona price calendar for January](docs/screenshots/route.png) |
| **Explore – destination tiles** | **Watched prices** |
| ![Direct destinations from Warsaw as tiles](docs/screenshots/explore.png) | ![Two watched flights with today's price](docs/screenshots/watched.png) |

| Phone – Polish version | Phone – dark mode |
|---|---|
| <img src="docs/screenshots/phone-match-pl.png" width="300" alt="Doleć na mecz on a phone, in Polish" /> | <img src="docs/screenshots/phone-day.png" width="300" alt="One day on a phone in dark mode" /> |

*Screenshots come from the demo mode (real airline answers saved for January 2027), taken by [`e2e/screenshots.mjs`](e2e/screenshots.mjs).*

## Features

| | |
|---|---|
| 🧭 **Explore** | Every direct destination as tiles sorted A–Z (or by distance / country) with the airlines that fly there – or on a map in airline colours. Pick a month to see only places with a flight then and the cheapest one-way price (seasonal routes drop out). Filter by whole continents, any number of countries and by airline. New routes show their start date. |
| ✈️ **City or airport** | The picker lists the airports airlines fly from as soon as it opens and searches all 4 000+ airports as you type (English or Polish – *Rome* or *Rzym*). Pick a whole city (Warsaw = Chopin + Modlin, London = 6 airports) or one airport of it. |
| 📅 **One day** | Every departure on e.g. *Saturday 16 January* as boarding passes: big airport codes (*WMI ✈ BGY*), times and flight number, the price with a *−15% vs typical* badge and the booking link. Ryanair shows at once; Wizz Air shows prices seen on Aviasales first and live prices fill in in the background. |
| 🧳 **Trip** | Out and back on any dates – outbound between two days, return between two days; suggested weekends one click away. The cheapest pair per city, also mixing airlines and airports of the same city, with a minimum time there and a total price limit. An empty result says what to change. |
| 🔎 **Route prices** | A month of prices in both directions, each day coloured by how good the price is, with *cheapest / typical / usual range / most expensive*. Arrows step between months (a flight on the 31st, the return early next month); an empty month shows the **nearest day with a flight** and jumps there. |
| ⚽ **Fly to a match** | Pick a club and one of its fixtures (league and European cups) – or any city, day and kickoff. The app finds airports near the stadium **in any country** (100 / 250 / 500 km), says by when you must land (1 hour + 1 minute per km to the stadium) and when you can fly back (the ride to the airport and 90 minutes there), checks the bus or train from the airport, and lists flights from all airports of your country (Poland by default) that land in time, flights back after the match and the cheapest pairs. No direct flight? **Connections with one change** (3 h minimum, separate tickets) on Ryanair, Wizz Air and other airlines (LOT, Austrian, Air Serbia…), also mixed. Fly out of and back to different places (a country, or a city ± km), one way or return; the flight straight to the stadium's city is always on top. Every trip says **where to sleep** – in the stadium's city, or by the airport of an early flight back – with a Booking.com search for your dates. |
| 💸 **Price rating** | Every fetched price is saved. A fare is compared with prices on the same city route ±30 days: cheaper than 80 % of them → *great*, 55 % → *good*, above the 75th percentile → *expensive*. |
| ⭐ **Watched prices** | *Watch price* on any flight, return trip or match trip (all its legs as one). The **Watched** tab shows today's price against the price when added (*↓ PLN 80 cheaper*), the lowest seen and a small history line; the tab counts the trips that got cheaper. Prices are checked when the page opens and every 3 hours while it stays open. A sold-out flight is said so; an airline that didn't answer keeps the last known price. |
| 🔗 **Share a search** | *Share this search* in every tab: the phone's share sheet, or a copied link (`#/match?from=WAW&date=…`) that opens the same tab, airport, dates and settings for a friend. |
| 🇵🇱 **English and Polish** | EN / PL switch; a Polish browser opens the Polish page. City and airport names (*Mediolan*, *Rzym*), countries, dates, prices in *zł* and the server's messages follow the language. |
| 📱 **Everywhere** | Prices in PLN at NBP exchange rates, light & dark mode, built for a phone first. |

## How it works

```mermaid
flowchart LR
    U[Browser<br/>React + Leaflet] -- "/api (X-Lang: en / pl)" --> A[ASP.NET Core API<br/>.NET 10]
    A --> D[Domain – pure C#<br/>search, pairing, ratings,<br/>match travel]
    A <--> C[(Cache + price history<br/>SQLite locally<br/>PostgreSQL in the cloud)]
    A -- "at once" --> R[ryanair.com]
    A -- "background queue" --> W[wizzair.com]
    A --> T[Travelpayouts / Aviasales<br/>other airlines]
    A --> F[Fixtures · Transitous · NBP]
```

- **Every airline answer is cached** (routes 24 h, fares 3–6 h): a repeated search asks nobody, and when an airline is down the
  last saved answer is used with a note.
- **Slow sources don't block the page.** Wizz Air answers are fetched one at a time by a background worker (`Channel<T>` +
  `BackgroundService`); the page shows what it has and polls until the rest arrives.
- **The rating is plain statistics** – percentiles of the saved prices of a city route around the date, computed in the Domain
  project, which has no database or HTTP code and is covered by unit tests.
- **Fly to a match** joins several things: clubs and stadium coordinates from Wikidata, fixtures, distances to every airport,
  airport time zones (kickoff is local time), flight calendars both ways, connections at hubs and a plan for the hotel nights.
- **Gentle on the airlines:** one request at a time per airline with a pause, everything cached, and at most 240 API requests a
  minute from one visitor on the public site.

## Data sources

| What | Source |
|---|---|
| Airports | [OurAirports](https://ourairports.com/data/) (public domain) – 4 000+ airports with scheduled service; city and airport names as the airlines write them (Ryanair, Wizz Air), Polish names for search |
| Routes & prices | The public search endpoints used by **ryanair.com** and **wizzair.com** (routes, cheapest fare per day, round trips, timetables) |
| Other airlines | [Travelpayouts Data API](https://support.travelpayouts.com/hc/en-us/articles/203956163) (free token) – the cheapest direct flight per day seen in Aviasales searches: LOT, TAP, Norwegian, easyJet… Used for destinations, route calendars and flights on a day; links go to Google Flights. Optional – without a token the app uses Ryanair and Wizz Air only. |
| Clubs & stadiums | [Wikidata](https://www.wikidata.org/) (CC0) – clubs of every UEFA top division with the stadium's coordinates, built once by [`tools/`](tools) |
| Fixtures | [fixturedownload.com](https://fixturedownload.com/) – Premier League, Championship, La Liga, Serie A, Bundesliga, Ligue 1, Eredivisie, Primeira Liga, Scottish Premiership, Süper Lig, Champions / Europa / Conference League, Nations League |
| Airport → stadium | [Transitous](https://transitous.org/) (community journey planner, no key) – buses and trains when its timetables have them; always a Google Maps transit link |
| Exchange rates | [NBP](https://api.nbp.pl/) table A |
| Map | [Leaflet](https://leafletjs.com/) + OpenStreetMap tiles |

Personal, non-commercial, low-volume use: one request at a time per airline with a pause between them, and every response
is cached (routes 24 h, fares 3–6 h), so the same search never asks the airline twice.

Why not every airline directly? Other European carriers (easyJet, LOT, Norwegian, SAS, Eurowings, Vueling, Transavia…) either
block automated requests or offer their fares only to contracted partners – so their prices come from the Travelpayouts cache.

## Tech stack

- **Backend:** .NET 10 minimal API, EF Core (SQLite on your computer, PostgreSQL on Neon in the cloud), background queue, rate limiting
- **Domain:** pure C# – airport search, metro areas, price statistics, trip pairing, match travel, booking links, airline JSON parsing
- **Frontend:** React 19 + TypeScript + Vite, Leaflet, no UI framework – a hand-made boarding-pass design
- **Tests:** xUnit (domain + API with `WebApplicationFactory`, also on PostgreSQL), Playwright (desktop + phone, English + Polish)
- **Delivery:** GitHub Actions → Docker image → Google Cloud Run, Workload Identity Federation (no keys)

## Testing

Tests never touch the internet. They run on **real airline answers saved once** ([`samples/airlines`](samples/airlines),
[`samples/match`](samples/match)): Warsaw departures on 16 January 2027, the weekend of 15–18 January, Warsaw ↔ Barcelona for
January, route maps, Modlin ⇄ Bergamo, Serie A fixtures and a bus timetable from Bergamo airport to San Siro.

| Level | What is checked |
|---|---|
| **Domain** (xUnit) | airport search (Polish/English, diacritics, metro areas), parsing of every airline answer, percentiles and verdicts, trip pairing across airlines, booking links, the landing margin before kickoff, time zones, airports near a border stadium, connections with a 3-hour change, hotel nights, watched-price matching |
| **API** (xUnit + `WebApplicationFactory`) | every endpoint, background Wizz Air fetch with polling, caching (the second search makes **zero** airline requests), an airline down → a note instead of an error, validation messages, Polish names and messages, the request limit per visitor |
| **Cloud** (xUnit on PostgreSQL) | the same API on a real PostgreSQL (a service container in CI), the Neon address format, pruning old data, copying the local history to the cloud |
| **End to end** (Playwright) | every tab on desktop and on a phone in both languages (no horizontal scroll), the airport picker, filters, own dates, airline links, the price calendar, fly to Inter – Juventus, share links, watched prices, the language switch |

**140 xUnit tests and 30 Playwright tests** run on every push; the [Playwright report](https://pawelosinskii.github.io/flight-radar-pl/)
is published to GitHub Pages. The same saved answers power a **demo mode** (`--Demo true`) used by the browser tests and the screenshots.

## Project structure

```
src/Domain        pure C#: airports, fares, prices, trips, football & match travel, hotel nights, watching
src/Api           ASP.NET Core: endpoints, airline clients, cache, background worker, EF Core (SQLite + PostgreSQL)
web               React + TypeScript page (Vite builds it into src/Api/wwwroot)
tests/Tests       xUnit – domain, API, cloud
e2e               Playwright tests and the screenshot script
samples           saved airline answers for the tests and the demo mode
tools             Python scripts that build the clubs & stadiums list from Wikidata
deploy            one-time Google Cloud setup
```

## Run locally (Windows)

Requirements: .NET 10 SDK, Node.js 22.

```powershell
.\start.cmd          # real prices from Ryanair and Wizz Air → http://localhost:5070
.\start.cmd -Demo    # demo mode: saved January 2027 prices, no internet, separate database
```

The database (cache and price history) lives in `%LOCALAPPDATA%\FlightRadar` – outside the repository.

Other airlines (optional): sign up at [travelpayouts.com](https://www.travelpayouts.com/) (free), join the Aviasales program and
keep the API token on your computer only:

```powershell
dotnet user-secrets set "Travelpayouts:Token" "<your token>" --project src\Api
```

Tests:

```powershell
dotnet test                                   # xUnit (PostgreSQL tests run when FR_TEST_POSTGRES is set)
cd web; npm ci; npm run build; cd ..
cd e2e; npm ci; npx playwright test           # Playwright (uses Edge locally)
```

## Deployment (Google Cloud Run + Neon)

- **`develop`** – everyday work; every push runs all the tests.
- **`main`** – production. Changes come only through a pull request `develop → main` (protected branch, green tests required).
  Every push to `main` builds a Docker image, deploys it to **Cloud Run** (europe-west1) and checks that the site answers.
- **Data** lives in a free **Neon** PostgreSQL database. The app creates its tables itself (EF Core migrations) and keeps them
  small: answers unused for 30 days and prices of past days are pruned daily.
- **No secrets in the repository:** the database address and the Travelpayouts token live in Google Secret Manager; GitHub
  deploys through Workload Identity Federation, trusted only for `main` of this repository.
- **Cheapest to a country:** in Explore, pick e.g. Canada or the USA and see its cities with the cheapest one-way tickets –
  changes allowed (recent Aviasales searches via Travelpayouts), each linked to a live search.
- **Visit counter without cookies:** the page reports that it was opened and which tab is looked at; only daily numbers
  are stored (people, openings, tabs, the linking site's host, phone or computer, language) – no addresses, no cookies,
  so no consent banner is needed. The owner reads them at `/#/stats` with a key.
- **Logs and errors:** in the cloud every log line is JSON with a severity Cloud Logging understands; any unhandled
  error is logged with its method, path and stack trace (no query strings, no addresses) and the page gets a short
  message instead. Google Error Reporting groups the errors; a [daily digest](.github/workflows/error-digest.yml)
  reads the last 24 hours at 07:00 and opens (or comments on) a *Production errors* issue when something went wrong.

One-time setup:
1. Create a Neon project (Europe) and copy its connection address.
2. In [Cloud Shell](https://shell.cloud.google.com): `gcloud config set project …`, clone this repository and run
   [`deploy/setup-gcp.sh`](deploy/setup-gcp.sh) – it asks for the Neon address and the Travelpayouts token.
3. Put the three printed values in *Settings → Secrets and variables → Actions → Variables*: `GCP_PROJECT`, `GCP_WIF_PROVIDER`, `GCP_DEPLOY_SA`.
4. For the daily error digest: run [`deploy/setup-logs.sh`](deploy/setup-logs.sh) once (a service account that may only read logs).
5. For the visit counter page (`/#/stats`): a repository secret `STATS_KEY` (any long password); without it the page is off.
6. Optional – copy the price history from your computer:
   `dotnet run --project src/Api -c Release -- --ConnectionStrings:Db "postgresql://…" --CopyFrom "%LOCALAPPDATA%\FlightRadar\flights.db"`.

## About

Built by [Paweł Osiński](https://github.com/PawelOsinskii) – a test automation engineer – with AI-assisted development
([Claude Code](https://claude.com/claude-code)) and a tester's habits: every feature comes with unit, API and browser tests.

## License

[MIT](LICENSE) © Paweł Osiński. Not affiliated with Ryanair, Wizz Air or any airline.
