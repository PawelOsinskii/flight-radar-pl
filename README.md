# ✈️ Flight Radar PL

[![CI](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml/badge.svg)](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml)
[![Test report](https://img.shields.io/badge/Playwright-test%20report-45ba4b)](https://pawelosinskii.github.io/flight-radar-pl/)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Where can I fly from here – and is this a good price?**
A personal deal finder for direct flights: pick a city or a single airport and see every direct destination, what flies on a given day,
where you can go and come back on any dates, and a month-long price calendar for a route.
Every price is rated against the history of prices on that route, so you know when it's a deal and when you would overpay.
Booking always happens on the airline's own website – the app links straight to a prefilled search there.

![Destinations from Warsaw on a map](docs/screenshots/routes.png)

## Features

| | |
|---|---|
| 🧭 **Explore** | Every direct destination as tiles sorted A–Z (or by distance / country), with the airlines that fly there – or on a map with airline colours. Pick a month to see only places with a flight then and the cheapest one-way price (seasonal routes drop out). Filter by whole continents, by any number of countries and by airline. New routes show their start date. |
| ✈️ **City or airport** | The picker shows the airports airlines fly from as soon as it opens and searches as you type (3+ letters, English or Polish – "Rome" or "Rzym"). Pick a whole city (Warsaw = Chopin + Modlin, London = 6 airports) or one airport of it. |
| 📅 **One day** | Every departure on e.g. *Saturday 16 January* as boarding passes: big airport codes (*WMI ✈ BGY*), date, times and flight number, with the price, a *−25% vs typical* badge and the booking link on the stub. Ryanair shows instantly; Wizz Air shows prices seen on Aviasales at once and live prices fill in in the background. |
| 🧳 **Trip** | Out and back on any dates – outbound between two days, return between two days (up to a week each, a trip up to 31 days). Suggested weekends are one click away. The cheapest pair per city, also mixing airlines and airports of the same city, with minimum time there and a total price limit. Other airlines (LOT, Austrian, …) come from return tickets seen on Aviasales, with one-click live searches on Skyscanner, Google Flights and Aviasales. An empty result says what to change. |
| 🔎 **Route price calendar** | Opened from a destination, a “Back to Explore” button returns to the list with its filters. A month of prices in both directions, each day coloured by how good the price is, with *cheapest / typical / usual range / most expensive*. An empty month tells you the **nearest day with a flight** (or that nobody flies the route directly) and jumps there in one click. Arrows above and below the calendars step to the previous or next month (a flight on the 31st, the return early next month). |
| ⚽ **Fly to a match** | A football-pitch view: pick a club of any European top division (almost 900 clubs with their stadiums, also the English Championship) and one of its fixtures – or any city, day and kickoff. The app finds airports near the stadium **in any country** (100 / 250 / 500 km), says by when you must land (1 hour + 1 minute per km to the stadium), checks the bus or train from the airport in free timetables, and lists flights from all airports of your country (Poland by default) that land in time, flights back after the match and the cheapest pairs. No direct flight? Connections with one change at a hub (3 h minimum, separate tickets) – on Ryanair and Wizz Air, and on other airlines seen on Aviasales (LOT, Austrian, Air Serbia…), also mixed. Big airports of other airlines near the stadium count too (Sarajevo, Munich…). Fly out of and back to different places (a country, or a city ± km), one way or return, the flight straight to the stadium's city always on top, and for every trip the night(s) to book – in the stadium's city or by the airport of an early flight back – with a Booking.com search for your dates. |
| 💸 **Price rating** | Every fetched price is saved. A price is compared with prices on the same city route ±30 days: cheaper than 80% of them → *great*, 55% → *good*, above the 75th percentile → *expensive*. |
| 🔗 **Book on the airline's site** | Ryanair and Wizz Air links open a prefilled search (date, route, return) on ryanair.com / wizzair.com. Other airlines → Google Flights. |
| ⭐ **Watched prices** | *Watch price* on any flight, return trip or match trip (all its legs as one). The **Watched** tab shows today's price against the price when you added it (*↓ PLN 80 cheaper*), the lowest seen and a small history line; the tab counts the trips that got cheaper. Prices are checked when the page opens and every 3 hours while it stays open – one request per route and month. The list lives only in the browser (no account); flown trips drop off; a sold-out flight is said so, an airline that didn't answer keeps the last known price. |
| 🇵🇱 **English and Polish** | EN / PL switch in the header; a Polish browser opens the Polish page. Everything follows: city and airport names (*Mediolan*, *Rzym*), countries, dates, prices in *zł*, the server's messages (header `X-Lang`). The choice is kept in the browser. |
| 🔗 **Share a search** | Every tab has *Share this search*: on a phone the share sheet, on a computer the link is copied. The link (e.g. `#/match?from=WAW&date=…`) opens the same search for a friend – the same tab, airport, dates and settings – with prices looked up again, so they are fresh. |
| 📱 **Everywhere** | Prices in PLN converted at NBP rates, light & dark mode, works on a phone. |

| Explore | One day | Trip | Route calendar | Fly to a match | Phone (dark) |
|---|---|---|---|---|---|
| ![Destination tiles](docs/screenshots/explore.png) | ![Flights on a chosen day](docs/screenshots/day.png) | ![Return trips](docs/screenshots/trip.png) | ![Route price calendar](docs/screenshots/route.png) | ![Flights to Inter – Juventus](docs/screenshots/match.png) | ![Phone, dark mode](docs/screenshots/phone-day.png) |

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

- **Backend:** .NET 10 minimal API, EF Core – SQLite on your computer, PostgreSQL (Neon) in the cloud – for the cache and price history, background queue (`Channel<T>` + `BackgroundService`), a per-visitor request limit
- **Domain:** pure C# – airport search, metro areas, price statistics (percentiles), trip windows and pairing, booking links, airline JSON parsing
- **Frontend:** React 19 + TypeScript + Vite, Leaflet
- **Tests:** xUnit (domain + API with `WebApplicationFactory`, also on PostgreSQL), Playwright (desktop + phone), GitHub Actions
- **Hosting:** Docker image on Google Cloud Run, deployed by GitHub Actions after the tests pass (Workload Identity Federation – no keys)

## Testing

Tests never touch the internet. They run on **real airline responses saved once** ([`samples/airlines`](samples/airlines)):
Warsaw departures on 16 Jan 2027, the weekend of 15–18 Jan, Warsaw ↔ Barcelona for January, Ryanair and Wizz Air route maps,
and for the match tab Modlin ⇄ Bergamo in January, Serie A fixtures and a bus timetable from Bergamo airport to San Siro ([`samples/match`](samples/match)).

- **Domain (xUnit):** airport search (Polish/English, diacritics, metro areas), parsing of every airline response, percentiles and price verdicts, trip pairing on any dates across airlines, booking links, the landing margin before kickoff, time zones, airports near a border stadium, connections with a 3-hour change, fixture team names (*Man Utd*, *Internazionale*).
- **API (xUnit + WebApplicationFactory):** search results, background Wizz Air fetch with polling, caching (the second search makes **zero** airline requests), a broken route doesn't block the search, Ryanair down → a note instead of an error, Wizz Air API version change picked up automatically, validation messages.
- **End-to-end (Playwright):** the five views on desktop and on a phone (no horizontal scroll), the city / airport picker, continent and country filters, own trip dates, links to the airline sites, the price calendar and the nearest flight of an empty month, flying to Inter – Juventus.
- **Cloud (xUnit):** the API tests also run on **PostgreSQL** (a service container in CI), the Neon address format, the request limit per visitor, pruning old data, copying the local history to the cloud.
- **CI:** every push runs all of it; the [Playwright report](https://pawelosinskii.github.io/flight-radar-pl/) is published to GitHub Pages.

The same saved responses power a **demo mode** (`--Demo true`), used by the browser tests and the screenshots above.

## Run locally (Windows)

Requirements: .NET 10 SDK, Node.js 22.

```powershell
.\start.cmd          # real prices from Ryanair and Wizz Air → http://localhost:5070
.\start.cmd -Demo    # demo mode: saved January 2027 prices, no internet, separate database
```

The database (cache and price history) lives in `%LOCALAPPDATA%\FlightRadar` – outside the repository.

Other airlines (optional): sign up at [travelpayouts.com](https://www.travelpayouts.com/) (free), join the Aviasales program
and store your API token locally – it never goes into the repository:

```powershell
dotnet user-secrets set "Travelpayouts:Token" "<your token>" --project src\Api
```

```powershell
dotnet test                                   # xUnit
cd web; npm ci; npm run build; cd ..
cd e2e; npm ci; npx playwright test           # Playwright (uses Edge locally)
```

## Deployment (Google Cloud Run + Neon)

Work goes to the `develop` branch (tests only). A pull request `develop → main` is merged when a release is approved;
every push to `main` that passes the tests is built into a Docker image and deployed to **Cloud Run** (europe-west1) by
the `deploy` job in [`ci.yml`](.github/workflows/ci.yml). `main` is protected: no direct pushes, only reviewed pull requests with green tests. The data lives in a free **Neon** PostgreSQL database; the app
creates its tables itself (EF Core migrations) and keeps them small (old answers and past days' prices are pruned daily).

One-time setup:
1. Create a Neon project (Europe) and copy its connection address.
2. In [Cloud Shell](https://shell.cloud.google.com): `gcloud config set project …`, clone this repository and run
   [`deploy/setup-gcp.sh`](deploy/setup-gcp.sh) – it asks for the Neon address and the Travelpayouts token (stored in
   Secret Manager) and sets up GitHub's access without any key file.
3. Put the three printed values in the repository's *Settings → Variables*: `GCP_PROJECT`, `GCP_WIF_PROVIDER`, `GCP_DEPLOY_SA`.
4. Optional: copy the price history from your computer –
   `dotnet run --project src/Api -c Release -- --ConnectionStrings:Db "postgresql://…" --CopyFrom "%LOCALAPPDATA%\FlightRadar\flights.db"`.

## License

[MIT](LICENSE) © Paweł Osiński. Not affiliated with Ryanair, Wizz Air or any airline.
