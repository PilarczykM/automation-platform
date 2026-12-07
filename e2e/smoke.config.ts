// Testy dymne zespołu: sprawdzają, że aplikacja działa po każdej zmianie na main.
// To nie jest materiał modułów szkoleniowych – testy uczestnika są w tests/ (playwright.config.ts).
// Uruchomienie: npx playwright test -c smoke.config.ts   (albo: make smoke)
import { defineConfig, devices } from '@playwright/test';
import { storageStatePath } from './smoke/global-setup';

export const BASE_URL = process.env.BASE_URL ?? 'http://localhost:8080';

export default defineConfig({
  testDir: './smoke/tests',
  outputDir: './test-results/smoke',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  reporter: [['list'], ['html', { open: 'never', outputFolder: 'playwright-report/smoke' }]],
  // Loguje admina i viewera przez API i zapisuje storageState do .auth/smoke/.
  globalSetup: './smoke/global-setup.ts',
  use: {
    baseURL: BASE_URL,
    locale: 'pl-PL',
    trace: 'retain-on-failure',
  },
  projects: [
    {
      name: 'admin',
      testIgnore: /.*\.viewer\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], storageState: storageStatePath('admin') },
    },
    {
      name: 'viewer',
      testMatch: /.*\.viewer\.spec\.ts/,
      use: { ...devices['Desktop Chrome'], storageState: storageStatePath('viewer') },
    },
  ],
});
