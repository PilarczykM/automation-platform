# Utrzymanie repozytorium (dla opiekunów szkolenia)

Ten dokument jest dla osób, które rozwijają aplikację i materiał szkoleniowy. Uczestnik szkolenia go nie potrzebuje: jego dokumentacja to [aplikacja.md](aplikacja.md), [specyfikacja](specyfikacja-aplikacji.md), [słowniczek](slowniczek.md) i [praca z branchami](praca-z-branchami.md). Macierz reguł i testów jest w [traceability.md](traceability.md).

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

Branche modułów nie zmieniają `e2e/smoke/`, dzięki czemu propagacja z `main` nie powoduje konfliktów.

## Branche szkoleniowe

### Zasady

- Aplikacja (BE i FE) jest identyczna na każdym branchu. Branche różnią się wyłącznie katalogiem `e2e/tests`, konfiguracją Playwright i plikiem `README.md` z materiałem danego modułu.
- Każdy moduł ma parę branchy: `NN-temat` (zadanie) i `NN-temat-rozwiazanie` (propozycja rozwiązania z wyjaśnieniem w README).
- Branch z rozwiązaniem powstaje z brancha zadania, dzięki czemu `git diff NN-temat..NN-temat-rozwiazanie` pokazuje dokładnie samo rozwiązanie.
- Każdy kolejny moduł startuje z rozwiązania poprzedniego, więc uczestnik nie ciągnie za sobą własnych błędów z wcześniejszych zadań.
- Zmiany w aplikacji robimy tylko na `main` i propagujemy skryptem.

```bash
scripts/propagate-branches.sh          # merge main → 00-… → 00-…-rozwiazanie → 01-… → …
scripts/propagate-branches.sh --push
make up && scripts/verify-branches.sh  # testy na każdym branchu *-rozwiazanie
```

Skrypt propagacji uruchamiaj zawsze w wersji z `main`: kopia na branchu modułu może być nieaktualna.

`README.md` nie jest propagowany: każdy branch ma własny materiał modułu (`.gitattributes`: `README.md merge=ours`). Zmianę we wspólnej części README modułu (np. instalacja w 00) robimy więc ręcznie na obu branchach pary.

### Mentor AI (`.claude/`)

`.claude/` konfiguruje Claude Code dla uczestników: styl odpowiedzi `Mentor` (`.claude/output-styles/mentor.md`, włączony w `.claude/settings.json`) i komendy `/podpowiedz`, `/quiz`, `/sprawdz-moj-test` (`.claude/skills/`). Projekt: [specyfikacja](superpowers/specs/2026-10-01-mentor-ai-design.md).

- Opiekun wyłącza mentora u siebie w `.claude/settings.local.json` (jest w `.gitignore`): `{ "outputStyle": "default" }`.
- `.claude/` zmieniamy tylko na `main` i propagujemy skryptem jak resztę. Nie edytujemy go na branchach modułów.
- Mapa kursu i zasady kodu są w `mentor.md`. Po dodaniu modułu albo zmianie zasad zaktualizuj też ten plik.

### Układ README modułu

Stały układ, żeby uczestnik zawsze wiedział, gdzie czego szukać:

1. Czego się nauczysz.
2. Wprowadzenie teoretyczne (krótko), z ramką „jak czytać tę składnię” dla nowych elementów TypeScriptu.
3. Materiały: fragment kursu wideo lub dokumentacji do obejrzenia/przeczytania.
4. Zadania, od najprostszego do najtrudniejszego; zadania dodatkowe oznaczone jako „dla chętnych”.
5. Jak sprawdzić, że działa.
6. Co powinno się zepsuć i dlaczego.
7. Wskazówki stopniowane: kierunek → API z linkiem do dokumentacji → fragment kodu.

Na branchu z rozwiązaniem README ma dodatkowo pełne wyjaśnienie zadań i sekcję „Nowe elementy w tym rozwiązaniu” (składnia i API, których README zadań nie wprowadził).

Zasada dla kodu rozwiązań: nie łam reguł, których uczy szkolenie (asercje web-first zamiast `expect(await …)`, locatory po roli zamiast CSS, asercja negatywna dopiero po sprawdzeniu, że strona pokazuje dane). Świadomy wyjątek opisz komentarzem.

### Moduły i reguły

| Branch | Czego się uczymy | Reguły domenowe |
|---|---|---|
| `00-srodowisko` | Docker, obraz i kontener, `compose.yaml` i `Dockerfile` linia po linii, logi, reset środowiska | — |
| `01-pierwszy-test` | uruchomienie testu, raport, tryb UI, trace, celowe zepsucie testu; strona logowania bez logowania | logowanie |
| `02-api` | piramida testów, `request`, status, body, przypadek negatywny, `error.code` | P1, P3, P6, U2, U3 |
| `03-storagestate` | logowanie raz zamiast w każdym teście, projekt `setup`, dwie role, „brak przycisku ≠ zablokowana operacja” | U1–U3 |
| `04-mocki` | `page.route()` z danymi JSON, symulacja `500` i braku sieci, czego mock nie wykryje | — |
| `05-e2e` | jedno pełne flow: dane przez API → akcja w UI → weryfikacja → sprzątanie; import CSV jako zadanie zaawansowane | realizacja bez błędów (dodanie, edycja), I1, IR1 |
| `06-refaktor` | naprawa złego testu, Page Object Model i własne fixtures jako odpowiedź na duplikację | — |
| `07-code-review` | przegląd MR z usterkami ręcznie i z pomocą AI | — |

Testy dymne zespołu (`e2e/smoke`) są na każdym branchu, ale nie należą do materiału modułów.
