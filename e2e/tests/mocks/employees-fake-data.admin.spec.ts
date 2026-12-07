import { test, expect } from '../../fixtures';
import { routeApi } from '../../support/api-mock';

// Pracownik w tym samym kształcie, w jakim zwraca go GET /api/employees (skopiowany z zakładki Network).
const employeeJson = (id: number, registryNumber: string) => ({
  id,
  registryNumber,
  rcpCardNumber: null,
  firstName: 'Mock',
  lastName: 'Testowy',
  active: true,
});

test('wymyślone dane JSON: lista pokazuje zamockowanego pracownika', async ({ page, employeesPage }) => {
  await employeesPage.goto();
  await routeApi(page, '/api/employees', (route) => route.fulfill({ json: [employeeJson(900001, 'MOCK-1')] }));

  await employeesPage.filterByStatus('Aktywni');

  await expect(employeesPage.row('MOCK-1')).toContainText('Mock');
  await expect(employeesPage.rows).toHaveCount(2); // nagłówek + jeden wiersz
});

test('HTML zamiast JSON: użytkownik widzi błąd – mock nie pasuje do aplikacji', async ({ page, employeesPage }) => {
  await employeesPage.goto();
  await routeApi(page, '/api/employees', (route) =>
    route.fulfill({ status: 200, contentType: 'text/html', body: '<tr><td>MOCK-1</td></tr>' }),
  );

  await employeesPage.filterByStatus('Aktywni');

  // Aplikacja oczekuje JSON-a. HTML nie da się odczytać, więc mimo statusu 200 aplikacja traktuje odpowiedź jako błąd,
  // a zamockowany wiersz nigdy nie pojawia się w tabeli
  await expect(employeesPage.messages.alert).toHaveText('Wystąpił błąd (200).');
  await expect(page.getByText('Brak pracowników.')).toBeVisible();
  await expect(page.getByText('MOCK-1')).toHaveCount(0);
});

test('mock hybrydowy: prawdziwa odpowiedź z dopisanym wierszem', async ({ page, employee, employeesPage }) => {
  await employeesPage.goto();
  await routeApi(page, '/api/employees', async (route) => {
    const response = await route.fetch(); // prawdziwe żądanie do serwera
    const employees = await response.json();
    await route.fulfill({ response, json: [...employees, employeeJson(900002, 'MOCK-2')] });
  });

  await employeesPage.filterByStatus('Aktywni');

  await expect(employeesPage.row('MOCK-2')).toBeVisible();
  // Prawdziwe dane też są: pracownik z fixture'a (aktywny) przyszedł z serwera obok dopisanego wiersza
  await expect(employeesPage.status(employee.registryNumber)).toHaveText('Aktywny');
});

/*
 * Zadanie 6 – czego te testy NIE wykryją (wszystkie byłyby zielone):
 * 1. Serwer zmienia kształt danych (np. inną nazwę pola) – mock dalej zwraca starą wersję.
 * 2. Serwer ignoruje parametr ?active=… i zwraca wszystkich – mock w ogóle go nie czyta.
 *    Łapie to test API: GET /api/employees?active=false zwraca tylko nieaktywnych.
 * 3. Dezaktywacja na serwerze nie działa – test z 500 nigdy jej nie wywołuje.
 *    Łapie to test bez mocka (moduł 05) albo test API POST /api/employees/{id}/deactivate.
 * 4. Serwer w tej sytuacji nigdy nie zwraca 500, tylko np. 409 z komunikatem – testujemy
 *    obsługę błędu, który może w praktyce nie występować, a pomijamy ten, który występuje.
 * Mock testuje reakcję UI na odpowiedź, a nie to, czy serwer tak odpowiada.
 */
