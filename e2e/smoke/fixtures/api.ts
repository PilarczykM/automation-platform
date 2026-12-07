import { test as base, expect, type APIRequestContext } from '@playwright/test';

/** Unikalny sufiks, żeby testy nie kolidowały ze sobą bez resetu bazy. */
export const unique = (prefix: string) =>
  `${prefix}-${Date.now().toString(36)}-${Math.random().toString(36).slice(2, 6)}`.toUpperCase();

export type Employee = {
  id: number;
  registryNumber: string;
  rcpCardNumber: string | null;
  firstName: string;
  lastName: string;
  active: boolean;
};

/** Helpery do przygotowania danych przez JSON API (sesja z storageState projektu). */
export class Api {
  constructor(private readonly request: APIRequestContext) {}

  async createEmployee(overrides: Partial<Omit<Employee, 'id' | 'active'>> = {}): Promise<Employee> {
    const res = await this.request.post('/api/employees', {
      data: { registryNumber: unique('EW'), firstName: 'Jan', lastName: 'Testowy', ...overrides },
    });
    expect(res.status(), await res.text()).toBe(201);
    return res.json();
  }

  async deactivate(id: number) {
    const res = await this.request.post(`/api/employees/${id}/deactivate`);
    expect(res.status()).toBe(200);
  }
}

export const test = base.extend<{ api: Api }>({
  api: async ({ request }, use) => {
    await use(new Api(request));
  },
});

export { expect };
