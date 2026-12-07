import { test, expect } from '../fixtures';
import { uniqueNumber } from '../support/data';

// Po refaktorze dawnego „test 1”. Dodanie przez formularz jest tu tematem testu, więc idzie przez UI.
test('admin dodaje pracownika przez formularz i dezaktywuje go', async ({ employeesPage }) => {
  const registryNumber = uniqueNumber();
  await employeesPage.goto();

  await employeesPage.addEmployee({ registryNumber, firstName: 'Jan', lastName: 'Kowalski' });

  await expect(employeesPage.messages.status).toHaveText(`Dodano pracownika ${registryNumber}.`);
  await expect(employeesPage.status(registryNumber)).toHaveText('Aktywny');

  await employeesPage.deactivateButton(registryNumber).click();

  await expect(employeesPage.status(registryNumber)).toHaveText('Nieaktywny');
  // Sprzątanie zbędne: pracownik kończy test jako nieaktywny, a dezaktywacja to temat testu.
});
