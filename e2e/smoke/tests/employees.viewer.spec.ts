import { test, expect } from '@playwright/test';

test('U1: viewer widzi listę, ale nie widzi operacji zapisu', async ({ page }) => {
  await page.goto('/employees');

  await expect(page.getByRole('heading', { level: 1, name: 'Pracownicy' })).toBeVisible();
  await expect(page.getByRole('button', { name: 'Dodaj pracownika' })).toHaveCount(0);
  await expect(page.getByRole('button', { name: /^Dezaktywuj / })).toHaveCount(0);
});
