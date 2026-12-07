# Plan: przepisanie aplikacji z Go na .NET + Angular

**Status (2026-12-04): kroki 1–9 wykonane.** Testy .NET, smoke i komplet testów z `07-code-review-rozwiazanie` przechodzą na nowym stosie, Lighthouse spełnia progi. Odstępstwo od planu poniżej: zamiast jednego kontenera są **dwa** (`api` i `app` z nginx), patrz „Architektura docelowa”.

## Cel

Zastąpić obecny backend i frontend w Go (net/http, templ, HTMX, sqlc, goose) nową implementacją:

- **backend:** .NET 10 (ASP.NET Core) w czystej architekturze,
- **frontend:** Angular (SPA),
- **baza:** bez zmian, PostgreSQL 17.

Testy Playwright (`e2e/tests`, `e2e/smoke`) zostają i służą jako testy akceptacyjne nowej implementacji. Dochodzą do nich testy Lighthouse.

Punkt wyjścia: komplet testów Playwright jest na branchu `07-code-review-rozwiazanie` (`e2e/tests`, `e2e/pages`, `e2e/fixtures.ts`, `e2e/support`). Na `main` katalog `e2e/tests` jest pusty, więc przed krokiem 7 trzeba przenieść te pliki na `main`.

Zasada nadrzędna: **zachowanie aplikacji widziane z zewnątrz się nie zmienia.** Dotyczy to kontraktu API, reguł biznesowych, etykiet, `data-testid`, komunikatów i adresów stron. Testy poprawiamy tylko tam, gdzie zależały od HTMX.

## Architektura docelowa

```
backend/
  Worktime.slnx
  src/
    Worktime.Domain/          encje i wartości: Employee, Realization, TimeOfDay, DateRange,
                              import CSV (parsowanie, deduplikacja, statusy), błędy domenowe (AppError + kody)
    Worktime.Application/     przypadki użycia (EmployeeService, RealizationService, ImportService,
                              AuthService, ResetService) i porty (repozytoria, ITxManager, IClock, IPasswordHasher)
    Worktime.Infrastructure/  PostgreSQL (Npgsql + Dapper), migracje SQL uruchamiane przy starcie,
                              transakcje (ambient tx), hashowanie haseł
    Worktime.Api/             ASP.NET Core: kontrolery/minimal API /api/*, sesja cookie, uprawnienia,
                              mapowanie błędów, /healthz
  tests/
    Worktime.Domain.Tests/          testy jednostkowe reguł (xUnit)
    Worktime.Application.Tests/     testy serwisów na fake'owych repozytoriach w pamięci
    Worktime.Api.Tests/             testy HTTP (WebApplicationFactory): statusy, kody błędów, U2/U3 dla każdej trasy
    Worktime.Infrastructure.Tests/  testy kontraktowe repozytoriów na PostgreSQL (Testcontainers)
    Worktime.ArchitectureTests/     kierunek zależności: Domain ← Application ← Infrastructure/Api
frontend/                     Angular (standalone components, signals), obraz nginx
```

Reguły zależności:

- `Domain` nie zależy od niczego.
- `Application` zależy tylko od `Domain`.
- `Infrastructure` i `Api` implementują porty `Application`.
- Pilnują tego referencje projektów i testy architektury (odpowiednik dzisiejszego `archtest/`).

Dwa kontenery: `api` (ASP.NET Core: `/api/*`, `/healthz`) i `app` (nginx: statyczny Angular z fallbackiem SPA na `index.html`, proxy `/api/` i `/healthz` do `api`). Na zewnątrz wystawiony jest tylko `app` na porcie 8080. Dzięki temu frontend i API mają jedno origin, cookie sesji działa bez CORS, a `BASE_URL` w testach się nie zmienia.

## Kontrakt do zachowania 1:1

### API (`/api/*`)

| Metoda | Ścieżka | Dostęp |
|---|---|---|
| POST | `/api/auth/login`, `/api/auth/logout` | publiczny |
| GET | `/api/auth/me` | zalogowany |
| GET | `/api/employees?active=`, `/api/employees/{id}` | zalogowany |
| POST | `/api/employees`, `/api/employees/{id}/activate`, `/deactivate` | ADMIN |
| GET | `/api/realizations?employeeId=&from=&to=`, `/api/realizations/{id}` | zalogowany |
| POST | `/api/realizations` | ADMIN |
| PATCH | `/api/realizations/{id}` (pole nieobecne = bez zmian, `null` = wyczyść) | ADMIN |
| POST | `/api/imports/realizations`, `/api/imports/work-time` (multipart `file`, limit 5 MB) | ADMIN |
| GET | `/api/imports`, `/api/imports/{id}` | zalogowany |
| POST | `/api/test/reset` (tylko gdy `TRAINING_MODE=true`) | ADMIN |
| GET | `/healthz` | publiczny |

Szczegóły, które testy sprawdzają, a łatwo je zgubić:

- Błąd ma format `{"error":{"code","message","field?"}}`. Mapowanie: walidacja 400, brak sesji 401 (`U3_NIEZALOGOWANY`), brak roli 403 (`U2_BRAK_UPRAWNIEN`), brak zasobu 404, konflikt 409, nieoczekiwany 500 (`BLAD_SERWERA`, bez szczegółów).
- Nieznana ścieżka `/api/*` zwraca JSON 404 `NIE_ZNALEZIONO`, a niepoprawne `{id}` też daje 404.
- JSON jest parsowany ściśle: nieznane pole albo zły typ daje 400 `NIEPOPRAWNE_ZADANIE`. Nazwy pól nie rozróżniają wielkości liter.
- Odpowiedzi: `rcpCardNumber`, `actualFrom` i `actualTo` jako `null`, gdy brak wartości. `employee` w realizacji tylko przy GET/listach. `rows` w imporcie tylko w szczegółach.
- Wszystkie kody błędów i statusy wierszy importu bez zmian (np. `R3_REALIZACJA_JUZ_ISTNIEJE`, `DUPLIKAT_W_PLIKU`). Komunikaty po polsku są identyczne jak dziś.
- Sesja to cookie `session` (HttpOnly, SameSite=Lax, 12 h), przechowywane w pamięci serwera, więc restart wylogowuje. Wylogowanie unieważnia sesję po stronie serwera, a logowanie odnawia identyfikator sesji.
- Ochrona przed CSRF (odpowiednik `CrossOriginProtection` z Go): żądania zapisu spoza tego samego origin są odrzucane.
- Konfiguracja przez `DATABASE_URL` (format URL, konwertowany na connection string Npgsql), `PORT` i `TRAINING_MODE`.
- Konta `admin`/`admin123` i `viewer`/`viewer123` są zakładane przy starcie.
- Baza na `tmpfs` w compose, czyli czysta przy każdym starcie.

### Reguły biznesowe

Bez zmian, z tą samą kolejnością sprawdzeń, bo wpływa ona na to, który kod błędu wraca:

- P1–P6, R1–R9, I1–I4, IR1–IR2, IC1–IC5, U1–U3.
- Uwaga na pułapki w .NET: `\d` w Regex łapie cyfry Unicode, a `$` dopuszcza końcowe `\n`. W walidacji HH:mm i RRRR-MM-DD trzeba użyć `[0-9]` i `\z`.

### UI (na tym opierają się page objecty i testy)

- Adresy: `/login`, `/employees` (z `?active=`), `/realizations` (z `?employeeId=&from=&to=`), `/imports`, `/imports/{id}`. `/` przekierowuje na `/employees`, a bez sesji na `/login`.
- Tytuł karty: `<Tytuł> – Ewidencja czasu pracy`. `lang="pl"`.
- Nagłówek: marka „Ewidencja czasu pracy”, nawigacja (Pracownicy, Realizacje, Importy, `aria-current="page"`), `data-testid="current-user"` w formacie „admin (ADMIN)”, przycisk „Wyloguj”. Bez sesji nie ma nawigacji.
- Logowanie: etykiety „Login” i „Hasło”, oba pola z `required`, a przeglądarka blokuje pusty formularz. W Angularze potrzebne jest `ngNativeValidate`, bo Angular domyślnie dodaje `novalidate`. Błędne hasło pokazuje `role="alert"` z „Nieprawidłowy login lub hasło.”, login zostaje, hasło jest czyszczone.
- Obszar komunikatów `#messages`: sukces jako `role="status"`, błąd jako `role="alert"`. Czyszczony przy kolejnej akcji i przy zmianie strony. Błąd formularza trafia **przy polu** (`aria-invalid="true"`, `aria-describedby` → `<id>-error` z `role="alert"`), a jeśli nie dotyczy pola, nad przyciskiem formularza. Na stronie ma być wtedy dokładnie jeden `alert`, bo wymaga tego strict mode Playwrighta.
- Pracownicy:
  - formularz z etykietami „Numer ewidencyjny”, „Numer karty RCP”, „Imię”, „Nazwisko” i przyciskiem „Dodaj pracownika”,
  - filtr „Status” z opcjami Wszyscy/Aktywni/Nieaktywni i wartościami `""`/`true`/`false`, zmiana filtra aktualizuje URL,
  - tabela `#employees-table`, wiersze `employee-row-<numer>`, komórka `employee-status`, przyciski „Dezaktywuj <numer>”/„Aktywuj <numer>” (aria-label),
  - komunikaty „Dodano pracownika X.”, „Dezaktywowano pracownika X.”.
- Realizacje:
  - formularz: „Pracownik” (select, wartość = id), „Data”, „Data od”, „Data do”, „Plan od”, „Plan do”, „Realizacja od”, „Realizacja do”, „Komentarz”, przycisk „Dodaj realizację”,
  - filtr: „Filtr: pracownik”, „Filtr: data od”, „Filtr: data do”, przycisk „Filtruj”,
  - wiersze `realization-row-<id>` z komórkami `plan-from`, `plan-to`, `actual-from`, `actual-to`, `comment`,
  - przycisk „Edytuj realizację <data> <numer>”, wyłączony dla nieaktywnego pracownika (R7),
  - edycja w wierszu: ukryte wizualnie etykiety pól i przyciski Zapisz/Anuluj,
  - komunikaty „Dodano N realizacji.”, „Zapisano realizację <data> <numer>.”.
- Importy:
  - pola „Plik CSV z realizacjami” i „Plik CSV z czasem pracy”, przyciski „Importuj realizacje” i „Importuj czas pracy”,
  - wynik w `#import-result` z `import-row-status-<linia>` i `summary-ok`/`summary-errors`/`summary-skipped`,
  - historia w `#imports-history` z linkiem „Szczegóły importu <plik>” do `/imports/<id>`,
  - komunikat „Zaimportowano plik X: OK n, błędne n, pominięte n.”,
  - błąd I2 przy polu pliku.
- Viewer nie widzi formularzy ani przycisków zapisu (U1).
- Błąd sieci pokazuje alert „Brak połączenia z serwerem.”, a odpowiedź 5xx alert „Wystąpił błąd serwera (<kod>). Spróbuj ponownie.”. W obu przypadkach widok zostaje bez zmian.

## Zmiany w testach Playwright („lekkie przebudowanie”)

Bez zmian (oparte na API albo na rolach, etykietach i `data-testid`):

- `tests/api/*`, `auth.setup.ts`, `login-*`, `pomiar-ui-api`, `employees*.spec.ts`, `employee-lifecycle`, `e2e/*`
- cały `e2e/smoke`. `waitForResponse(...endsWith('/employees'))` łapie też `POST /api/employees`.

Do przepisania, bo mockują fragmenty HTML z HTMX:

- `support/htmx.ts` zastępuje `support/api-mock.ts`. Przechwytuje tylko żądania `fetch`/`xhr` pod ścieżką `/api/...`.
- `tests/mocks/employees-errors.admin.spec.ts`: 500 i `abort` na `/api/employees...`. Asercje komunikatów zostają.
- `tests/mocks/employees-filter.admin.spec.ts`: 500 na `GET /api/employees`.
- `tests/mocks/employees-fake-data.admin.spec.ts`: mock zwraca JSON z wymyślonym pracownikiem. Test „JSON zamiast HTML” zamienia się w „HTML zamiast JSON / zły kształt danych”, bo lekcja „mock niezgodny z kontraktem” zostaje. Mock hybrydowy dopisuje pracownika do prawdziwej odpowiedzi JSON.
- Page objecty: `goto()` czeka, aż lista się wczyta (tabela renderuje się po odpowiedzi API). Bez tego mock zarejestrowany po `goto()` mógłby przechwycić pierwsze ładowanie listy.
- Komentarze wspominające HTMX trzeba zaktualizować.

## Testy Lighthouse (nowe)

- Narzędzie: `@lhci/cli` (Lighthouse CI) w katalogu `e2e/lighthouse/` albo jako osobny projekt npm.
- Strony: `/login` bez sesji oraz `/employees`, `/realizations` i `/imports` po zalogowaniu. Logowanie przez skrypt `puppeteerScript` albo wstrzyknięcie cookie z `POST /api/auth/login`.
- Progi (asercje `lighthouserc`): accessibility ≥ 0.95, best-practices ≥ 0.9, performance ≥ 0.8, SEO = 1 (desktop). Konkretne wartości ustalimy po pierwszym pomiarze.
- Uruchomienie: `make lighthouse` lokalnie (aplikacja z `make up`) i `make lighthouse-docker` w kontenerze. Raporty HTML w `e2e/lighthouse/reports/`.
- Dane: przed pomiarem kilku pracowników i realizacji przez API, żeby strony nie mierzyć na pustej tabeli.

## Kolejność prac

1. **Szkielet .NET.** Solution, cztery projekty, testy architektury, `/healthz`, konfiguracja z env, Dockerfile (Node build → `dotnet publish` → `aspnet:10.0`, healthcheck przez `dotnet Worktime.Api.dll healthcheck`).
2. **Domena + testy jednostkowe.** Przeniesienie reguł i testów z `internal/domain` (calendar, employee, realization, importing, apperr, user).
3. **Aplikacja + fake'i.** Serwisy, porty, magazyn w pamięci z transakcjami, testy z `internal/app`.
4. **Infrastruktura.** Migracja SQL 1:1 z `00001_init.sql`, repozytoria Dapper, mapowanie naruszeń unikalności po nazwie constraintu, testy kontraktowe na Testcontainers.
5. **API.** Trasy z tabelą uprawnień, sesja, ścisły JSON, multipart, testy HTTP z `internal/adapters/http/server/{api,auth}_test.go`. Kryterium: `e2e/tests/api` i `smoke/tests/auth-api` przechodzą na nowym backendzie.
6. **Angular.** Layout, logowanie, guard, obsługa błędów (interceptor), strony pracowników, realizacji i importów zgodne z kontraktem UI. Dev server z proxy `/api` → backend.
7. **Testy Playwright.** Przebudowa mocków i page objectów, pełny przebieg `make e2e` i `make smoke` na zielono.
8. **Lighthouse.** Konfiguracja, progi, cele w Makefile.
9. **Sprzątanie.** Usunięcie `cmd/`, `internal/`, `archtest/`, `go.mod`, `go.sum`, `sqlc.yaml`, `.golangci.yml`. Aktualizacja `Makefile`, `compose.yaml`, `.dockerignore`, `.gitignore` i dokumentacji, która opisuje Go/HTMX.

Każdy krok kończy się zielonymi testami. Kod Go usuwamy dopiero w kroku 9, więc do tego czasu można porównywać zachowanie obu wersji.

## Do ustalenia

- Czy zostawiamy `TRAINING_MODE` i `/api/test/reset` pod tą nazwą.
- Docelowe progi Lighthouse i czy mierzymy też wersję mobilną.
- Czy Angular ma mieć własne testy jednostkowe (Jest/Vitest), czy UI pokrywa wyłącznie Playwright.
- Pipeline CI (GitHub Actions): build, testy .NET, e2e, smoke, Lighthouse.
