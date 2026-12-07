import { expect, type APIRequestContext } from '@playwright/test';
import { uniqueNumber } from './data';

export type Employee = {
  id: number;
  registryNumber: string;
  rcpCardNumber: string | null;
  firstName: string;
  lastName: string;
  active: boolean;
};

export type Realization = {
  id: number;
  employeeId: number;
  date: string;
  planFrom: string;
  planTo: string;
  actualFrom: string | null;
  actualTo: string | null;
  comment: string;
};

/** Dane nowego pracownika. `?` = pole opcjonalne: czego nie podasz, to createEmployee() uzupełni samo. */
type NewEmployee = {
  registryNumber?: string;
  rcpCardNumber?: string;
  firstName?: string;
  lastName?: string;
};

/**
 * Klient API do PRZYGOTOWANIA danych i sprawdzania stanu systemu.
 * Zakłada sukces – nieudane przygotowanie ma przerwać test od razu, z czytelnym błędem.
 * Nie nadaje się do testowania reguł API (moduł 02): tam status i kod błędu są tematem testu.
 */
export class Api {
  constructor(private readonly request: APIRequestContext) {}

  // `overrides: NewEmployee = {}` – parametr jest opcjonalny; bez niego dostajesz domyślną Annę Nowak
  // z unikalnym numerem. `...overrides` na końcu nadpisuje domyślne pola tymi, które podałeś.
  async createEmployee(overrides: NewEmployee = {}): Promise<Employee> {
    const response = await this.request.post('/api/employees', {
      data: { registryNumber: uniqueNumber(), firstName: 'Anna', lastName: 'Nowak', ...overrides },
    });
    // Asercja-strażnik. Drugi argument expect to własna wiadomość błędu: treść odpowiedzi serwera
    expect(response.status(), await response.text()).toBe(201);
    return response.json();
  }

  async getEmployee(id: number): Promise<Employee> {
    const response = await this.request.get(`/api/employees/${id}`);
    expect(response.status()).toBe(200);
    return response.json();
  }

  async deactivate(id: number): Promise<void> {
    const response = await this.request.post(`/api/employees/${id}/deactivate`);
    expect(response.status()).toBe(200);
  }

  async realizationsOf(employeeId: number): Promise<Realization[]> {
    const response = await this.request.get(`/api/realizations?employeeId=${employeeId}`);
    expect(response.status()).toBe(200);
    return response.json();
  }
}
