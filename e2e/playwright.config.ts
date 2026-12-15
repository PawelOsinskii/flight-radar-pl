import { defineConfig, devices } from '@playwright/test'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

// Tryb pokazowy: zapisane odpowiedzi linii zamiast internetu, „dziś” = 15.12.2026, świeża baza w katalogu tymczasowym.
const db = join(tmpdir(), `flight-radar-e2e-${Date.now()}.db`)
const port = 5098
const channel = process.env.CI ? undefined : 'msedge'   // lokalnie Edge z systemu, w CI Chromium z Playwright

export default defineConfig({
  testDir: './tests',
  workers: 1,
  retries: 0,
  reporter: [['html', { open: 'never' }], ['list']],
  use: { baseURL: `http://localhost:${port}`, locale: 'pl-PL', timezoneId: 'Europe/Warsaw', trace: 'retain-on-failure', screenshot: 'only-on-failure' },
  projects: [
    { name: 'desktop', testMatch: 'flights.spec.ts', use: { ...devices['Desktop Chrome'], channel } },
    { name: 'telefon', testMatch: 'phone.spec.ts', use: { ...devices['Pixel 7'], channel } },
  ],
  webServer: {
    command: `dotnet run --project ../src/Api -c Release --no-launch-profile -- --urls http://localhost:${port} --DbPath "${db}" --Demo true`,
    url: `http://localhost:${port}/api/health`,
    timeout: 180_000,
    reuseExistingServer: false,
  },
})
