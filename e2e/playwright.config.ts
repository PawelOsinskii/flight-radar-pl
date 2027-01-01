import { defineConfig, devices } from '@playwright/test'
import { tmpdir } from 'node:os'
import { join } from 'node:path'

// Demo mode: saved airline answers instead of the internet, "today" = 15.12.2026, a fresh database in the temp folder.
const db = join(tmpdir(), `flight-radar-e2e-${Date.now()}.db`)
const port = 5098
const config = process.env.E2E_CONFIG ?? 'Release'   // Debug when a running app locks the Release build
const channel = process.env.CI ? undefined : 'msedge'   // locally the system Edge, in CI Playwright's Chromium

export default defineConfig({
  testDir: './tests',
  workers: 1,
  retries: 0,
  reporter: [['html', { open: 'never' }], ['list']],
  use: { baseURL: `http://localhost:${port}`, locale: 'en-GB', timezoneId: 'Europe/Warsaw', trace: 'retain-on-failure', screenshot: 'only-on-failure' },
  projects: [
    { name: 'desktop', testMatch: ['flights.spec.ts', 'trust.spec.ts'], use: { ...devices['Desktop Chrome'], channel } },
    { name: 'phone', testMatch: 'phone.spec.ts', use: { ...devices['Pixel 7'], channel } },
  ],
  webServer: {
    command: `dotnet run --project ../src/Api -c ${config} --no-launch-profile -- --urls http://localhost:${port} --DbPath "${db}" --Demo true --Stats:Key e2e-stats-key`,
    url: `http://localhost:${port}/api/health`,
    timeout: 180_000,
    reuseExistingServer: false,
  },
})
