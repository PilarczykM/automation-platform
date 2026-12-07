# Automation Platform

Aplikacja webowa do ewidencji czasu pracy (pracownicy, realizacje zmian oraz importy plików CSV) rozwijana jako platforma do:

1. Rozwoju prostej aplikacji webowej (**Angular** + **.NET 10** + **PostgreSQL 17**) oraz jej warstwy wizualnej.
2. Pilnowania niezmienników domenowych i weryfikacji reguł biznesowych wieloma technikami testowymi:
   - testy jednostkowe domeny i aplikacji (`Worktime.Domain.Tests`, `Worktime.Application.Tests`),
   - testy architektury (`Worktime.ArchitectureTests`),
   - testy kontraktowe i integracyjne na PostgreSQL z użyciem Testcontainers (`Worktime.Infrastructure.Tests`),
   - testy HTTP/API na `TestServer` (`Worktime.Api.Tests`),
   - testy Playwright: smoke, API, mocki (`page.route()`), UI oraz pełne flow E2E (`e2e/`),
   - testy wydajnościowe / jakościowe Lighthouse (`e2e/lighthouse/`).

## Szybki start (Docker)

Wymagany jest wyłącznie **Docker / Docker Compose** (brak konieczności lokalnej instalacji SDK czy Node.js).

```bash
git clone https://github.com/PilarczykM/automation-platform.git
cd automation-platform
make up
```

Aplikacja będzie dostępna pod adresem `http://localhost:8080`.

Domyślne konta startowe:
- `admin` / `admin123` (rola `ADMIN`)
- `viewer` / `viewer123` (rola `VIEWER`)

Zatrzymanie stosu:

```bash
make down
```

## Uruchamianie testów

### Testy backendu (.NET 10 w kontenerze)

```bash
docker run --rm -v "$PWD":/work -w /work mcr.microsoft.com/dotnet/sdk:10.0 bash -c \
  'dotnet build backend/Worktime.slnx && for p in Worktime.Domain.Tests Worktime.Application.Tests Worktime.Api.Tests Worktime.ArchitectureTests; do dotnet test --no-build backend/tests/$p || exit 1; done'
```

Sprawdzenie formatowania:

```bash
docker run --rm -v "$PWD":/work -w /work mcr.microsoft.com/dotnet/sdk:10.0 \
  dotnet format backend/Worktime.slnx --verify-no-changes
```

### Testy Playwright i Lighthouse (Docker)

Przy uruchomionej aplikacji (`make up`):

```bash
make smoke-docker        # testy dymne (e2e/smoke/)
make e2e-docker          # testy API, mocków, UI i E2E (e2e/tests/)
make lighthouse-docker   # audyt Lighthouse (czyści dane aplikacji)
```

## Dokumentacja

- [docs/specyfikacja-aplikacji.md](docs/specyfikacja-aplikacji.md) — reguły biznesowe i niezmienniki domenowe (`P1`, `R3`, `I1`, `U1`–`U3` itd.).
- [docs/aplikacja.md](docs/aplikacja.md) — konta, endpointy API, kody błędów i selektory UI.
- [docs/traceability.md](docs/traceability.md) — macierz pokrycia reguł testami na kolejnych warstwach.
- [docs/utrzymanie.md](docs/utrzymanie.md) — architektura backendu i frontendu oraz konwencje kodu.
