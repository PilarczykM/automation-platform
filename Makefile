COMPOSE ?= docker compose
SOLUTION := backend/Worktime.slnx
UNIT_TEST_PROJECTS := Worktime.Domain.Tests Worktime.Application.Tests Worktime.Api.Tests Worktime.ArchitectureTests

.DEFAULT_GOAL := help

.PHONY: help test test-integration lint check run run-frontend up down restart logs e2e e2e-docker smoke smoke-docker lighthouse lighthouse-docker

help:
	@printf '%s\n' \
	  'Uruchomienie (Docker / Colima):' \
	  '  make up                 baza + API + frontend na http://localhost:8080' \
	  '  make down               zatrzymanie (dane w bazie znikają)' \
	  '  make restart            przebudowa po zmianach w kodzie' \
	  '  make logs               logi API i frontendu na żywo' \
	  '' \
	  'Uruchomienie lokalne (hot reload):' \
	  '  make run                API na :5080 (wymaga DATABASE_URL)' \
	  '  make run-frontend       Angular na :4200 z proxy do :5080' \
	  '' \
	  'Testy backendu:' \
	  '  make test               testy jednostkowe .NET' \
	  '  make test-integration   repozytoria na PostgreSQL (Testcontainers)' \
	  '  make lint               format .NET + build Angulara' \
	  '  make check              lint + test' \
	  '' \
	  'Testy na działającej aplikacji (najpierw make up):' \
	  '  make smoke              testy dymne Playwright' \
	  '  make e2e                testy Playwright z e2e/tests' \
	  '  make lighthouse         Lighthouse (czyści dane aplikacji!)' \
	  '  make smoke-docker, e2e-docker, lighthouse-docker   to samo w kontenerze' \
	  '' \
	  'Konta: admin / admin123, viewer / viewer123'

test:
	dotnet build $(SOLUTION)
	@for p in $(UNIT_TEST_PROJECTS); do dotnet test --no-build backend/tests/$$p || exit 1; done

test-integration:
	dotnet test backend/tests/Worktime.Infrastructure.Tests

lint:
	dotnet format $(SOLUTION) --verify-no-changes
	cd frontend && npm ci && npx ng build

check: lint test

run:
	PORT=5080 dotnet run --project backend/src/Worktime.Api

run-frontend:
	cd frontend && npm ci && npx ng serve

up:
	$(COMPOSE) up -d --build

down:
	$(COMPOSE) down

restart: down up

logs:
	$(COMPOSE) logs -f api app

e2e:
	cd e2e && npm ci && npx playwright install chromium && npx playwright test --pass-with-no-tests

e2e-docker:
	$(COMPOSE) --profile e2e run --rm playwright

smoke:
	cd e2e && npm ci && npx playwright install chromium && npx playwright test -c smoke.config.ts

smoke-docker:
	$(COMPOSE) --profile e2e run --rm smoke

lighthouse:
	cd e2e/lighthouse && npm ci && npm run lighthouse

lighthouse-docker:
	$(COMPOSE) --profile e2e run --rm lighthouse
