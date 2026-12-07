import { test, expect } from '../fixtures';
import { users } from '../support/users';

test('błędne hasło pokazuje komunikat i zostawia wpisany login', async ({ page, loginPage }) => {
  await loginPage.goto();

  await loginPage.login(users.admin.login, 'zle-haslo');

  await expect(loginPage.error).toHaveText('Nieprawidłowy login lub hasło.');
  await expect(loginPage.loginInput).toHaveValue(users.admin.login);
  await expect(loginPage.passwordInput).toBeEmpty();
  await expect(page.getByRole('navigation')).toHaveCount(0);
});

test('pusty formularz nie jest wysyłany do serwera', async ({ page, loginPage }) => {
  const posts: string[] = [];
  page.on('request', (request) => {
    if (request.method() === 'POST') posts.push(request.url());
  });
  await loginPage.goto();

  // Walidację robi przeglądarka (atrybut required), serwer nie dostaje żądania
  await expect(loginPage.loginInput).toHaveAttribute('required', '');
  await expect(loginPage.passwordInput).toHaveAttribute('required', '');

  await loginPage.submitButton.click();

  await expect(page).toHaveURL(/\/login$/);
  await expect(loginPage.error).toHaveCount(0);
  expect(posts).toEqual([]);
});
