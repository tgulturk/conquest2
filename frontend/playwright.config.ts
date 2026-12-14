import { defineConfig, devices } from '@playwright/test'

// Runs against the production-like stack of deploy/compose.e2e.yml, which must already be up.
export default defineConfig({
  testDir: './e2e',
  // The tests share one world, whose speed they set.
  workers: 1,
  timeout: 90_000,
  expect: { timeout: 20_000 },
  globalSetup: './e2e/setup.ts',
  use: {
    baseURL: 'https://localhost:8443',
    // Caddy signs "localhost" with its own authority.
    ignoreHTTPSErrors: true,
    trace: 'retain-on-failure',
  },
  projects: [{ name: 'chromium', use: { ...devices['Desktop Chrome'] } }],
})
