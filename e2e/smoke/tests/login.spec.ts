import { test, expect } from '@playwright/test';

test.describe('logowanie przez UI', () => {
  test.use({ storageState: { cookies: [], origins: [] } });

  test('admin loguje się i widzi listę pracowników', async ({ page }) => {
    await page.goto('/');
    await expect(page).toHaveURL(/\/login$/);

    await page.getByLabel('Login').fill('admin');
    await page.getByLabel('Hasło').fill('admin123');
    await page.getByRole('button', { name: 'Zaloguj' }).click();

    await expect(page.getByRole('heading', { level: 1, name: 'Pracownicy' })).toBeVisible();
    await expect(page.getByTestId('current-user')).toHaveText('admin (ADMIN)');
  });

  test('błędne hasło pokazuje komunikat', async ({ page }) => {
    await page.goto('/login');
    await page.getByLabel('Login').fill('admin');
    await page.getByLabel('Hasło').fill('zle-haslo');
    await page.getByRole('button', { name: 'Zaloguj' }).click();

    await expect(page.getByRole('alert')).toHaveText('Nieprawidłowy login lub hasło.');
  });
});
