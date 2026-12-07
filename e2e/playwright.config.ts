import { defineConfig, devices } from '@playwright/test';
import { users } from './support/users';

// Adres aplikacji. Lokalnie: http://localhost:8080 (docker compose up -d).
// Kontener Playwright z compose współdzieli sieć z aplikacją, więc też używa localhost.
const BASE_URL = process.env.BASE_URL ?? 'http://localhost:8080';

export default defineConfig({
  // Tu trafiają Twoje testy.
  testDir: './tests',
  fullyParallel: true,
  forbidOnly: !!process.env.CI,
  retries: process.env.CI ? 1 : 0,
  // list – wynik w terminalu, html – raport: npx playwright show-report
  reporter: [['list'], ['html', { open: 'never' }]],
  use: {
    baseURL: BASE_URL,
    locale: 'pl-PL',
    // Nagranie przebiegu (trace) zostaje tylko dla testów, które nie przeszły.
    trace: 'retain-on-failure',
  },
  projects: [
    // Loguje admina i viewera, zapisuje sesje do .auth/ (plik tests/auth.setup.ts).
    { name: 'setup', testMatch: /.*\.setup\.ts/ },
    {
      // Testy bez logowania: strona logowania (moduł 01), API (moduł 02).
      name: 'anonim',
      testIgnore: /.*\.(admin|viewer)\.spec\.ts/,
      use: { ...devices['Desktop Chrome'] },
    },
    {
      name: 'admin',
      testMatch: /.*\.admin\.spec\.ts/,
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: users.admin.storageState },
    },
    {
      name: 'viewer',
      testMatch: /.*\.viewer\.spec\.ts/,
      dependencies: ['setup'],
      use: { ...devices['Desktop Chrome'], storageState: users.viewer.storageState },
    },
  ],
});
