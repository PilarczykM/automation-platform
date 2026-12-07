# Utrzymanie repozytorium

Ten dokument opisuje architekturę i zasady rozwoju aplikacji. Pozostała dokumentacja: [aplikacja.md](aplikacja.md), [specyfikacja](specyfikacja-aplikacji.md), [słowniczek](slowniczek.md). Macierz reguł i testów jest w [traceability.md](traceability.md).

Stos: backend ASP.NET Core (.NET 10, Npgsql + Dapper, BCrypt), frontend Angular (SPA), PostgreSQL 17, Docker Compose. Samodzielny binarny docker-compose: `make up COMPOSE=docker-compose`.

## Architektura

Dwa kontenery: `api` (ASP.NET Core, bez portu na zewnątrz) i `app` (nginx ze zbudowanym Angularem). `app` serwuje SPA i przekazuje `/api/` oraz `/healthz` do `api`, więc przeglądarka i testy widzą jedno origin `http://localhost:8080`.

```
backend/
  Worktime.slnx
  src/
    Worktime.Domain/          czysta domena: Calendar, Employees, Realizations, Importing, Users, Errors (AppError + ErrorCodes)
    Worktime.Application/     przypadki użycia (EmployeeService, RealizationService, ImportService, AuthService, ResetService)
                              i porty (repozytoria, ITxManager, IClock, IPasswordHasher) – Ports.cs
    Worktime.Infrastructure/  Postgres/ (migracje SQL w Migrations/, repozytoria Dapper, ambient tx), Security/ (BCrypt)
    Worktime.Api/             Hosting/ (konfiguracja z env, start, healthcheck), Http/ (tabela tras z uprawnieniami U2/U3,
                              sesja, CSRF, ścisły JSON, multipart, mapowanie błąd domenowy → kod HTTP)
  tests/
    Worktime.Testing/         fake'i in-memory z prawdziwym rollbackiem transakcji + kontrakt repozytoriów (Contract/)
    Worktime.Domain.Tests/ Worktime.Application.Tests/ Worktime.Api.Tests/
    Worktime.Infrastructure.Tests/   kontrakt repozytoriów na PostgreSQL (Testcontainers)
    Worktime.ArchitectureTests/      kierunek zależności między projektami
frontend/                     Angular: src/app/ (strony w pages/, api.ts, interceptor http-errors.ts), nginx.conf, Dockerfile
e2e/                          Playwright + TypeScript; e2e/lighthouse – testy Lighthouse
```

Zależności wskazują do środka: `Infrastructure/Api → Application → Domain`. `Worktime.ArchitectureTests` psuje build, gdy domena albo aplikacja zacznie zależeć od innego projektu albo frameworka (Npgsql, ASP.NET Core).

Kody błędów są w [ErrorCodes.cs](../backend/src/Worktime.Domain/Errors/ErrorCodes.cs). Po dodaniu kodu zaktualizuj tabelę w [aplikacja.md](aplikacja.md#kody-błędów). Tak samo przy nowym `data-testid` albo nazwie dostępnej przycisku: tabela w sekcji „Elementy UI przydatne w testach”.

## Praca metodą TDD

```bash
make test               # kilka sekund: domena, aplikacja, HTTP (fake'i, TestServer), architektura
make test-integration   # kontrakty repozytoriów na PostgreSQL (Testcontainers, wymaga Dockera)
make check              # lint (dotnet format, build Angulara) + test
dotnet test backend/Worktime.slnx --filter "DisplayName~R3"   # testy jednej reguły
```

Cykl: najpierw czerwony test z identyfikatorem reguły w nazwie, potem minimalny kod, potem refaktoryzacja. Nowa trasa zapisu bez `Access.Write` wywala `Routes_EveryNonGetRouteRequiresWriteAccess`.

Testcontainers odczytują aktywny kontekst Dockera (`docker context`), więc z Colimą działają bez dodatkowych zmiennych.

Lokalnie bez Dockera dla aplikacji: `make run` (API na `:5080`, wymaga `DATABASE_URL`, np. `postgres://app:app@localhost:5432/app?sslmode=disable`; `TRAINING_MODE=true` włącza `POST /api/test/reset`) i `make run-frontend` (`ng serve` na `:4200` z proxy `/api` → `:5080`).

## Testy Lighthouse

`e2e/lighthouse` to osobny projekt npm z `@lhci/cli`. `make lighthouse` (aplikacja z `make up`) albo `make lighthouse-docker`.

- `seed.mjs` **czyści dane** (`POST /api/test/reset`) i dodaje pracowników, realizacje i import, żeby nie mierzyć pustych tabel.
- Mierzone strony: `/login` bez sesji oraz `/employees`, `/realizations`, `/imports` po zalogowaniu (`login.cjs` loguje przez formularz).
- Progi (desktop, mediana z 3 przebiegów): accessibility ≥ 0.95, best-practices ≥ 0.9, performance ≥ 0.8, SEO = 1 (w tym `meta-description` i `robots-txt` jako osobne asercje).
- Raporty HTML i JSON: `e2e/lighthouse/reports/`.

## Testy dymne zespołu

- `smoke/global-setup.ts` loguje `admin` i `viewer` przez `POST /api/auth/login` i zapisuje `storageState` w `e2e/.auth/smoke/`.
- Projekty to `admin` (wszystkie specy oprócz `*.viewer.spec.ts`) i `viewer` (`*.viewer.spec.ts`).
- `smoke/fixtures/api.ts` ma helpery do przygotowania danych przez API oraz `unique()` do generowania unikalnych numerów.
- Uwaga: `request.newContext()` w runnerze dziedziczy `storageState` projektu. Dla żądania bez zalogowania trzeba podać `storageState: { cookies: [], origins: [] }`.

Testy dymne (`e2e/smoke`) pilnują podstawowych ścieżek na `main`.

## Zasady pisania testów

- Stosuj asercje web-first zamiast `expect(await …)`, locatory po roli zamiast selektorów CSS oraz sprawdzaj załadowanie danych przed asercją negatywną. Świadomy wyjątek opisz komentarzem.
