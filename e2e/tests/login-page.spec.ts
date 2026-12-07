import { test, expect } from '../fixtures';

// Strona logowania to jedyna strona dostępna bez logowania. Sprawdzamy, co widać przed zalogowaniem.
test('strona logowania pokazuje formularz', async ({ page, loginPage }) => {
  await loginPage.goto();

  await expect(page).toHaveTitle('Logowanie – Ewidencja czasu pracy');
  await expect(loginPage.heading).toBeVisible();
  await expect(page.getByText('Ewidencja czasu pracy')).toBeVisible();

  await expect(loginPage.loginInput).toBeVisible();
  await expect(loginPage.loginInput).toBeEmpty();
  await expect(loginPage.passwordInput).toBeVisible();
  await expect(loginPage.passwordInput).toBeEmpty();
  await expect(loginPage.passwordInput).toHaveAttribute('type', 'password');
  await expect(loginPage.submitButton).toBeVisible();
});

test('niezalogowany użytkownik nie widzi nawigacji ani swojego loginu', async ({ page, loginPage }) => {
  await loginPage.goto();

  await expect(page.getByRole('navigation')).toHaveCount(0);
  await expect(page.getByTestId('current-user')).toHaveCount(0);
});

test('strona główna bez logowania przekierowuje na logowanie', async ({ page, loginPage }) => {
  await page.goto('/');

  await expect(page).toHaveURL(/\/login$/);
  await expect(loginPage.heading).toBeVisible();
});
