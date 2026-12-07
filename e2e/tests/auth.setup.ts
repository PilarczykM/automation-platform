import { test as setup, expect } from '@playwright/test';
import { users } from '../support/users';

// Uruchamia się przed projektami admin i viewer (dependencies w playwright.config.ts).
for (const user of Object.values(users)) {
  setup(`logowanie: ${user.login}`, async ({ request }) => {
    const response = await request.post('/api/auth/login', {
      data: { login: user.login, password: user.password },
    });
    expect(response.status()).toBe(200);

    await request.storageState({ path: user.storageState });
  });
}
