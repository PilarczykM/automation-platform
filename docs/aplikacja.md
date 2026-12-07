# Worktime QA Dojo — aplikacja szkoleniowa: pracownicy, realizacje i czas pracy

Uproszczony system ewidencji czasu pracy, który służy za środowisko do nauki automatyzacji testów (Playwright + TypeScript). Ten dokument jest dla uczestnika szkolenia: jak uruchomić aplikację, jakie ma konta, API, kody błędów i elementy przydatne w testach.

- Reguły biznesowe (P1, R3…) opisuje [specyfikacja](specyfikacja-aplikacji.md). To Twoja „dokumentacja wymagań”.
- Pojęcia ze szkolenia wyjaśnia [słowniczek](slowniczek.md).
- Jak przechodzić między modułami i nie zgubić swojej pracy: [praca z branchami](praca-z-branchami.md).
- Architektura, TDD, propagacja branchy i inne sprawy dla opiekunów repozytorium są w [docs/utrzymanie.md](utrzymanie.md). Uczestnik nie musi tego czytać.

## Szybki start

```bash
docker compose up -d --build        # albo: make up
open http://localhost:8080          # Windows/WSL: otwórz adres w przeglądarce
```

| Login | Hasło | Rola |
|---|---|---|
| `admin` | `admin123` | ADMIN – wszystkie operacje |
| `viewer` | `viewer123` | VIEWER – tylko przegląd |

Baza działa na `tmpfs`, więc `docker compose down && docker compose up -d` zawsze daje identyczny, pusty stan z dwoma użytkownikami.

`POST /api/test/reset` (tylko ADMIN, tylko przy `TRAINING_MODE=true`) czyści pracowników, realizacje i historię importów. **W prawdziwych projektach takiego endpointu nie ma**: tam stosujemy unikalne dane w każdym teście i sprzątanie przez API.

## Testy Playwright

W `e2e/` są dwa niezależne zestawy testów, które korzystają z jednego `package.json`:

| Zestaw | Katalog | Konfiguracja | Po co |
|---|---|---|---|
| testy uczestnika | `e2e/tests/` | `playwright.config.ts` (domyślna) | materiał modułów szkoleniowych; na `main` pusty |
| testy dymne zespołu | `e2e/smoke/` | `smoke.config.ts` | pilnują, że aplikacja działa po zmianie na `main` |

Swoje testy piszesz w `e2e/tests/`. Katalogu `e2e/smoke/` nie zmieniaj.

```bash
make up
make e2e            # testy uczestnika, lokalny Node (npm ci, Chromium, playwright test)
make e2e-docker     # testy uczestnika w kontenerze mcr.microsoft.com/playwright (profil "e2e")
make smoke          # testy dymne, lokalny Node
make smoke-docker   # testy dymne w kontenerze
```

`make` to skrót do dłuższych poleceń zapisanych w pliku `Makefile`. `make e2e` robi to samo co `cd e2e && npm ci && npx playwright install chromium && npx playwright test`.

## API

Wszystkie endpointy JSON leżą pod `/api/*`. Sesja to cookie `session`, wspólne dla API i UI.

| Metoda | Ścieżka | Odpowiedź |
|---|---|---|
| POST | `/api/auth/login` `{login, password}` | `200 {login, role}` / `401` |
| POST | `/api/auth/logout` | `204` |
| GET | `/api/auth/me` | `200 {login, role}` |
| GET | `/api/employees?active=true\|false` | `200 [employee]` |
| POST | `/api/employees` `{registryNumber, rcpCardNumber?, firstName, lastName}` | `201 employee` |
| GET | `/api/employees/{id}` | `200 employee` |
| POST | `/api/employees/{id}/activate`, `/deactivate` | `200 employee` |
| GET | `/api/realizations?employeeId=&from=&to=` | `200 [realization]` (z obiektem `employee`) |
| POST | `/api/realizations` `{employeeId, date \| dateFrom+dateTo, planFrom, planTo, actualFrom?, actualTo?, comment?}` | `201 [realization]` (zawsze tablica) |
| GET | `/api/realizations/{id}` | `200 realization` |
| PATCH | `/api/realizations/{id}` `{planFrom?, planTo?, actualFrom?, actualTo?, comment?}` | `200 realization`: pole nieobecne zostaje bez zmian, `null` czyści |
| POST | `/api/imports/realizations`, `/api/imports/work-time` (multipart, pole `file`) | `200 import` z `summary` i `rows` |
| GET | `/api/imports`, `/api/imports/{id}` | `200` (lista bez `rows`, szczegóły z `rows`) |
| POST | `/api/test/reset` | `204` |

Znak `?` przy polu znaczy „opcjonalne”.

Formularz logowania w przeglądarce wysyła to samo żądanie `POST /api/auth/login` co testy API. Różnica jest tylko po stronie klienta: przeglądarka dostaje cookie sesji i przechodzi na listę pracowników.

## Kody błędów

Błędy mają postać `{"error": {"code": "R3_REALIZACJA_JUZ_ISTNIEJE", "message": "…", "field": "date"}}`. `code` jest stały i to jego sprawdzamy w testach. `message` jest dla człowieka i może się zmienić. `field` wskazuje pole formularza, jeśli błąd dotyczy jednego pola.

| Kod | Status HTTP | Kiedy |
|---|---|---|
| `NIEPOPRAWNE_DANE_LOGOWANIA` | 401 | zły login lub hasło |
| `U3_NIEZALOGOWANY` | 401 | żądanie bez zalogowania |
| `U2_BRAK_UPRAWNIEN` | 403 | VIEWER próbuje zapisu |
| `NIEPOPRAWNE_ZADANIE` | 400 | zły JSON, nieznane pole, `date` razem z `dateFrom`/`dateTo` |
| `WYMAGANE_POLE` | 400 | brak wymaganej wartości |
| `ZLY_FORMAT_DATY` | 400 | data nie w formacie `RRRR-MM-DD` |
| `NIE_ZNALEZIONO` | 404 | zasób o podanym id nie istnieje |
| `P1_NUMER_EWIDENCYJNY_ZAJETY` | 409 | duplikat numeru ewidencyjnego (także `abc1 ` vs `ABC1`, reguła P6) |
| `P2_NUMER_KARTY_ZAJETY` | 409 | duplikat numeru karty RCP |
| `P3_IMIE_PUSTE`, `P3_NAZWISKO_PUSTE` | 400 | puste imię lub nazwisko (także same spacje) |
| `R1_PRACOWNIK_NIE_ISTNIEJE` | 404 | realizacja dla nieistniejącego pracownika |
| `R2_PRACOWNIK_NIEAKTYWNY` | 409 | realizacja dla nieaktywnego pracownika |
| `R3_REALIZACJA_JUZ_ISTNIEJE` | 409 | pracownik ma już realizację tego dnia |
| `R4_PLAN_KONIEC_NIE_PO_POCZATKU`, `R4_REALIZACJA_KONIEC_NIE_PO_POCZATKU` | 400 | „do” nie jest później niż „od” |
| `R5_REALIZACJA_NIEPELNA` | 400 | podano tylko jedno z pól „Realizacja od/do” |
| `R6_ZAKRES_DAT_ODWROCONY` | 400 | data „do” przed datą „od” |
| `R7_PRACOWNIK_NIEAKTYWNY` | 409 | edycja realizacji nieaktywnego pracownika |
| `R8_ZAKRES_ZA_DLUGI` | 400 | zakres dłuższy niż 31 dni |
| `R9_ZLY_FORMAT_GODZINY` | 400 | godzina nie w formacie `HH:mm` |
| `BRAK_PLIKU` | 400 | import bez pliku |
| `I2_PUSTY_PLIK`, `I2_ZLY_NAGLOWEK`, `I2_ZLE_KODOWANIE` | 400 | plik importu odrzucony w całości |
| `BLAD_SERWERA` | 500 | nieoczekiwany błąd aplikacji |

Statusy pojedynczych wierszy importu (`OK`, `BLEDNE_DANE`, `PRACOWNIK_NIE_ISTNIEJE`…) to co innego: są w body odpowiedzi importu, a opisuje je [specyfikacja](specyfikacja-aplikacji.md#statusy-wiersza-importu).

## Elementy UI przydatne w testach

Najpierw szukaj elementu po roli i etykiecie (`getByRole`, `getByLabel`), tak jak widzi go użytkownik. Nie znasz nazwy elementu? Otwórz tryb UI Playwrighta (`npx playwright test --ui`) albo `npx playwright codegen http://localhost:8080` i użyj celownika (**Pick locator**): kliknij element, a Playwright podpowie locator.

**Komunikaty**

| Co | Jak znaleźć |
|---|---|
| sukces (np. „Dodano pracownika EW-1.”) | `getByRole('status')` w obszarze `#messages` |
| błąd ogólny (403, 404, 5xx, brak sieci) | `getByRole('alert')` w obszarze `#messages` |
| błąd przy polu formularza | `getByRole('alert')` pod polem; pole ma `aria-invalid="true"` |

**Przyciski w wierszach tabel** mają nazwę dostępną z numerem wiersza, więc `name: 'Dezaktywuj'` dopasuje wszystkie naraz:

| Przycisk | Nazwa dostępna |
|---|---|
| Dezaktywuj / Aktywuj | `Dezaktywuj EW-123`, `Aktywuj EW-123` |
| Edytuj realizację | `Edytuj realizację 2026-11-02 EW-123` (data, potem numer) |
| Szczegóły importu | `Szczegóły importu plik.csv` |

**`data-testid`** jest tylko tam, gdzie rola i etykieta nie wystarczą (`page.getByTestId('…')`):

| `data-testid` | Element |
|---|---|
| `current-user` | zalogowany użytkownik w nagłówku, np. `admin (ADMIN)` |
| `employee-row-<numer ewidencyjny>` | wiersz pracownika, np. `employee-row-EW-123` |
| `employee-status` | komórka statusu pracownika w wierszu (`Aktywny` / `Nieaktywny`) |
| `realization-row-<id>` | wiersz realizacji |
| `plan-from`, `plan-to`, `actual-from`, `actual-to`, `comment` | komórki wiersza realizacji |
| `summary-ok`, `summary-errors`, `summary-skipped` | liczniki w podsumowaniu importu (po wysłaniu pliku i na stronie szczegółów importu) |
| `import-row-<linia>`, `import-row-status-<linia>` | wiersz wyniku importu i jego status; nagłówek pliku to linia 1, więc pierwszy wiersz danych to `import-row-status-2` |
| `import-<id>`, `import-ok`, `import-errors`, `import-skipped` | wiersz i liczniki w tabeli historii importów |

Wewnątrz wiersza szukaj dalej od wiersza, np. `page.getByTestId('employee-row-EW-123').getByTestId('employee-status')`.
