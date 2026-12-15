# ✈️ Flight Radar PL

[![CI](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml/badge.svg)](https://github.com/PawelOsinskii/flight-radar-pl/actions/workflows/ci.yml)
[![Test report](https://img.shields.io/badge/Playwright-test%20report-45ba4b)](https://pawelosinskii.github.io/flight-radar-pl/)
[![License: MIT](https://img.shields.io/badge/license-MIT-blue.svg)](LICENSE)

**Where can I fly from here – and is this a good price?**
A personal flight finder: pick any airport and see on a map every direct destination, what flies on a given day,
where you can go for the weekend, and a month-long price calendar for a route.
Every price is rated against the history of prices on that route, so you know when it's a deal and when you would overpay.
Booking always happens on the airline's own website – the app links straight to a prefilled search there.

> 🇵🇱 **Po polsku:** wybierasz lotnisko (Warszawa, Walencja, Dublin…) i widzisz na mapie wszystkie loty bezpośrednie,
> loty w wybrany dzień, wyjazdy na weekend i kalendarz cen trasy. Przy każdej cenie ocena „🔥 świetna / 👍 dobra / typowa / 💸 drogo”
> na tle typowych cen tej trasy. Bilety kupujesz na stronie linii – link otwiera od razu gotowe wyszukiwanie. Projekt do użytku prywatnego.

![Destinations from Warsaw on a map](docs/screenshots/routes.png)

## Features

| | |
|---|---|
| 🗺️ **Where from here** | All direct destinations from a city (all its airports together – Warsaw = Chopin + Modlin, London = 6 airports), on a map with airline colours and as a list by country. Filter by country or airline – e.g. Dublin → Poland shows which Polish airports you can reach directly. New routes show their start date. |
| 📅 **On a chosen day** | Every departure on e.g. *Saturday 16 January*, cheapest first, with price pins on the map, departure times and flight numbers. Ryanair shows instantly, Wizz Air fills in in the background (one polite request at a time). |
| 🏖️ **Weekend** | Out on Fri/Sat, back on Sun/Mon – the cheapest pair per city, also mixing airlines and airports of the same city. Minimum time there: 6 h / 1 day / 1.5 days / 2 days. |
| 🔎 **Route price calendar** | A month of prices in both directions, each day coloured by how good the price is, with *cheapest / typical / usual range / most expensive*. One click swaps the direction. |
| 💸 **Price rating** | Every fetched price is saved. A price is compared with prices on the same city route ±30 days: cheaper than 80% of them → *great*, 55% → *good*, above the 75th percentile → *expensive*. |
| 🔗 **Book on the airline's site** | Ryanair and Wizz Air links open a prefilled search (date, route, return) on ryanair.com / wizzair.com. Other airlines → Google Flights. |
| 🇵🇱 **Polish UI** | Polish city names (Rzym, Walencja, Londyn…), search in Polish or English, prices in PLN (NBP exchange rates), light & dark mode, works on a phone. |

| Day view | Weekend | Route calendar | Phone (dark) |
|---|---|---|---|
| ![Flights on a chosen day](docs/screenshots/day.png) | ![Weekend trips](docs/screenshots/weekend.png) | ![Route price calendar](docs/screenshots/route.png) | ![Phone, dark mode](docs/screenshots/phone-day.png) |

## Data sources

| What | Source |
|---|---|
| Airports | [OurAirports](https://ourairports.com/data/) (public domain) – 4 000+ airports with scheduled service; Polish names from Ryanair and Wizz Air airport lists |
| Routes & prices | The public search endpoints used by **ryanair.com** and **wizzair.com** (routes, cheapest fare per day, round trips, timetables) |
| Exchange rates | [NBP](https://api.nbp.pl/) table A |
| Map | [Leaflet](https://leafletjs.com/) + OpenStreetMap tiles |

Personal, non-commercial, low-volume use: one request at a time per airline with a pause between them, and every response
is cached (routes 24 h, fares 3–6 h), so the same search never asks the airline twice.
LOT and other carriers have no public price API – they are planned via route lists + a free price-cache API.

## Tech stack

- **Backend:** .NET 10 minimal API, EF Core + SQLite (cache and price history), background queue (`Channel<T>` + `BackgroundService`)
- **Domain:** pure C# – airport search, metro areas, price statistics (percentiles), weekend pairing, booking links, airline JSON parsing
- **Frontend:** React 19 + TypeScript + Vite, Leaflet
- **Tests:** xUnit (domain + API with `WebApplicationFactory`), Playwright (desktop + phone), GitHub Actions

## Testing

Tests never touch the internet. They run on **real airline responses saved once** ([`samples/airlines`](samples/airlines)):
Warsaw departures on 16 Jan 2027, the weekend of 15–18 Jan, Warsaw ↔ Barcelona for January, Ryanair and Wizz Air route maps.

- **Domain (xUnit):** airport search (Polish/English, diacritics, metro areas), parsing of every airline response, percentiles and price verdicts, weekend pairing across airlines, booking links.
- **API (xUnit + WebApplicationFactory):** search results, background Wizz Air fetch with polling, caching (the second search makes **zero** airline requests), a broken route doesn't block the search, Ryanair down → a note instead of an error, Wizz Air API version change picked up automatically, validation messages.
- **End-to-end (Playwright):** the four views on desktop and on a phone (no horizontal scroll), filters, links to the airline sites, the price calendar.
- **CI:** every push runs all of it; the [Playwright report](https://pawelosinskii.github.io/flight-radar-pl/) is published to GitHub Pages.

The same saved responses power a **demo mode** (`--Demo true`), used by the browser tests and the screenshots above.

## Run locally (Windows)

Requirements: .NET 10 SDK, Node.js 22.

```powershell
.\start.cmd          # real prices from Ryanair and Wizz Air → http://localhost:5070
.\start.cmd -Demo    # demo mode: saved January 2027 prices, no internet, separate database
```

The database (cache and price history) lives in `%LOCALAPPDATA%\FlightRadar` – outside the repository.

```powershell
dotnet test                                   # xUnit
cd web; npm ci; npm run build; cd ..
cd e2e; npm ci; npx playwright test           # Playwright (uses Edge locally)
```

## License

[MIT](LICENSE) © Paweł Osiński. Not affiliated with Ryanair, Wizz Air or any airline.
