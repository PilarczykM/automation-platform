import { test, expect } from '../fixtures';
import { users } from '../support/users';

// Ta sama wiedza („admin może się zalogować”) sprawdzona dwiema drogami – porównaj czasy w raporcie.
test('pomiar UI: admin loguje się przez formularz', async ({ page, loginPage }) => {
  await loginPage.goto();
  await loginPage.login(users.admin.login, users.admin.password);

  await expect(page.getByRole('heading', { name: 'Pracownicy' })).toBeVisible();
});

test('pomiar API: admin loguje się przez API', async ({ request }) => {
  await request.post('/api/auth/login', { data: { login: users.admin.login, password: users.admin.password } });

  const me = await request.get('/api/auth/me');

  expect(me.status()).toBe(200);
  expect((await me.json()).login).toBe(users.admin.login);
});
