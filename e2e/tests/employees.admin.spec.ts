import { test, expect } from '../fixtures';

// Plik *.admin.spec.ts → projekt "admin": test startuje już zalogowany (storageState).
test('admin widzi listę pracowników z filtrem statusu', async ({ page, employeesPage }) => {
  await employeesPage.goto();

  await expect(employeesPage.listHeading).toBeVisible();
  await expect(employeesPage.statusFilter).toHaveValue('');
  await expect(page.getByRole('columnheader', { name: 'Numer ewidencyjny' })).toBeVisible();
});

test('admin widzi formularz dodawania pracownika', async ({ page, employeesPage }) => {
  await employeesPage.goto();

  await expect(employeesPage.formHeading).toBeVisible();
  await expect(employeesPage.addButton).toBeVisible();
  await expect(page.getByTestId('current-user')).toHaveText('admin (ADMIN)');
});
