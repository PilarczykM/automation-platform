# Słowniczek

Pojęcia, które pojawiają się w szkoleniu, z odniesieniem do pracy testera manualnego. W nawiasie moduł, w którym pojęcie pojawia się pierwszy raz. Nie musisz uczyć się tej strony na pamięć: wracaj do niej, gdy trafisz na nieznane słowo.

## Terminal i narzędzia

| Pojęcie | Co to jest |
|---|---|
| **terminal** (00) | okno, w którym wpisujesz polecenia zamiast klikać. macOS: Cmd+Spacja → „Terminal”. Windows: terminal WSL (Ubuntu). |
| **katalog, `cd`** (00) | katalog = folder. `cd e2e` wchodzi do folderu `e2e`, `cd ..` wychodzi piętro wyżej, `pwd` pokazuje, gdzie jesteś. |
| **Homebrew, `brew`** (00) | instalator programów na macOS z terminala, jak sklep z aplikacjami. |
| **`curl`** (00) | Postman w terminalu: wysyła żądanie HTTP i wypisuje odpowiedź. |
| **`make`** (00) | skróty do dłuższych poleceń zapisane w pliku `Makefile`. `make up` = `docker compose up -d --build`. |
| **VS Code** (00) | edytor kodu, w którym piszesz testy. Rozszerzenie „Playwright Test for VSCode” pozwala uruchamiać testy jednym kliknięciem. |
| **npm, `npm ci`** (01) | instalator bibliotek JavaScript. `npm ci` instaluje dokładnie te wersje, które zapisano w `package-lock.json`. |
| **`npx`** (01) | uruchamia narzędzie zainstalowane przez npm, np. `npx playwright test`. |
| **`package.json`** (01) | lista bibliotek, których potrzebuje projekt testowy. Zmiana w nim to zmiana dla całego zespołu. |
| **zmienna środowiskowa** (07) | ustawienie przekazane programowi z zewnątrz. `CI=1 npx playwright test` ustawia `CI` tylko dla tego jednego polecenia. |

## Git

Szczegóły: [praca z branchami](praca-z-branchami.md).

| Pojęcie | Co to jest |
|---|---|
| **repozytorium** | projekt z pełną historią zmian. |
| **branch** | osobna wersja plików w tym samym repozytorium. Każdy moduł szkolenia to branch. |
| **commit** | zapisany stan plików z opisem, jak wersja dokumentu. |
| **diff** | różnice między dwiema wersjami: `-` usunięte, `+` dodane. |
| **stash** | schowek na niezapisane zmiany. |
| **merge request (MR)** | prośba o przejrzenie i włączenie zmian z jednego brancha do drugiego. W GitHubie to samo nazywa się pull request (PR). |
| **code review** (07) | przegląd cudzego kodu przed włączeniem, jak przegląd przypadków testowych kolegi. |

## Docker

| Pojęcie | Co to jest |
|---|---|
| **obraz** (00) | płyta instalacyjna: gotowa, niezmienna paczka z aplikacją. |
| **kontener** (00) | zainstalowany i uruchomiony program z tej płyty. Z jednego obrazu można uruchomić wiele kontenerów. |
| **Docker Compose, `compose.yaml`** (00) | przepis na uruchomienie kilku kontenerów naraz (u nas: aplikacja + baza). |
| **port** (00) | „numer drzwi”, przez które łączysz się z aplikacją. `8080:8080` = port komputera : port kontenera. |
| **healthcheck** (00) | automatyczne sprawdzenie, czy kontener naprawdę działa, nie tylko czy wystartował. Stan `healthy` = zdrowy. |
| **`tmpfs`** (00) | dysk w pamięci. Baza na `tmpfs` po restarcie jest pusta, więc każdy start daje ten sam stan. |
| **Colima** (00) | darmowy silnik Dockera na macOS (zamiast Docker Desktop). Po restarcie komputera uruchamiasz go poleceniem `colima start`. |

## HTTP i API

| Pojęcie | Co to jest |
|---|---|
| **API, endpoint** (02) | „drzwi dla programów”. Endpoint to jeden adres, np. `POST /api/employees`. |
| **metoda HTTP** (00) | rodzaj żądania: `GET` pobiera, `POST` tworzy lub wykonuje akcję, `PATCH` zmienia część danych. |
| **status HTTP** (00) | liczba w odpowiedzi: `2xx` sukces, `4xx` błąd po stronie wysyłającego (np. `400` złe dane, `401` niezalogowany, `403` brak uprawnień, `404` nie ma, `409` konflikt), `5xx` błąd serwera. |
| **body** (02) | treść żądania lub odpowiedzi, u nas w formacie JSON. |
| **JSON** (02) | zapis danych w postaci `{"klucz": "wartość"}`. Nawiasy `{}` to obiekt, `[]` to lista. |
| **nagłówek (header)** (04) | dodatkowa informacja przy żądaniu, np. `Content-Type: application/json` mówi, że treść jest w formacie JSON. |
| **cookie, sesja** (02) | „opaska na rękę” po zalogowaniu. Przeglądarka i `request` odsyłają ją z każdym żądaniem, więc serwer wie, kim jesteś. |
| **SPA, fetch** (04) | nasza aplikacja to SPA (Single Page Application): przeglądarka ładuje stronę raz, a potem pobiera dane z API w tle (`fetch`) jako JSON i sama odświeża fragment ekranu. Te żądania w tle przechwytuje `page.route()`. |

## TypeScript: jak czytać kod

| Zapis | Jak czytać |
|---|---|
| `const x = 5` (01) | stała: nazwana wartość, której nie zmieniasz. |
| `let x` (05) | zmienna: wartość, którą możesz później zmienić. |
| `'tekst'` i `` `EW-${numer}` `` (01, 02) | napis. W odwrotnych apostrofach (backtick, klawisz pod Esc) można wstawić wartość przez `${…}`. Taki napis może też mieć wiele linii. |
| `{ login: 'admin' }` (02) | obiekt: zestaw pól z wartościami. |
| `['a', 'b']` (01) | tablica: lista wartości. `lista.push(x)` dopisuje na koniec. |
| `() => { … }` (01) | funkcja: „kroki do wykonania później”. Playwright wywoła je, gdy przyjdzie pora. |
| `async` / `await` (01) | `await` = „poczekaj, aż ta czynność się skończy, zanim przejdziesz dalej”. Funkcja z `await` w środku musi mieć `async`. |
| `({ page })` (01) | funkcja testu prosi Playwrighta o gotowe narzędzia, tu kartę przeglądarki `page`. |
| `const { error } = obiekt` (02) | destrukturyzacja: wyjmij pole `error` z obiektu do stałej o tej samej nazwie. |
| `import { test } from '…'` / `export` (01, 06) | `export` udostępnia coś z pliku, `import` bierze to z innego pliku. |
| `: string`, `: number` (01) | typ: podpowiedź dla edytora, jaka wartość tu pasuje. Nie zmienia działania testu. |
| `number \| undefined` (05) | „liczba albo nic”. `undefined` = jeszcze bez wartości. |
| `warunek ? a : b` (04) | krótki `if`: jeśli warunek, to `a`, w przeciwnym razie `b`. |
| `...obiekt` (03) | „skopiuj tu wszystkie pola z tego obiektu”. |
| `class`, `constructor`, `this` (06) | klasa to szablon obiektu; `constructor` wykonuje się przy `new Klasa()`; `this.` = „moje, tego obiektu”. |
| **wyrażenie regularne** `/…/` (01) | wzorzec tekstu. `/login/` = „zawiera login”, `^` = „zaczyna się od”, `$` = „kończy się na”, `.*` = „cokolwiek”, `\.` = „dosłownie kropka”. |

## Playwright

| Pojęcie | Co to jest |
|---|---|
| **test** (01) | przypadek testowy zapisany kodem: kroki + oczekiwany rezultat. |
| **asercja, `expect`** (01) | oczekiwany rezultat, np. `expect(nagłówek).toBeVisible()`. |
| **asercja web-first** (01) | asercja na elemencie strony (`await expect(locator)…`), która sama czeka i ponawia sprawdzenie (domyślnie do 5 s). `expect(zwykłaWartość)` nie czeka. |
| **asercja negatywna** (01) | sprawdzenie, że czegoś **nie ma** (`toHaveCount(0)`, `not.toBeVisible()`). Przechodzi też na pustej stronie, więc najpierw sprawdź, że strona pokazuje dane. |
| **locator** (01) | przepis na znalezienie elementu, np. `page.getByRole('button', { name: 'Zaloguj' })`. |
| **`getByRole`, `name`** (01) | szuka elementu po roli (przycisk, nagłówek, pole) i nazwie widocznej dla użytkownika. `name` dopasowuje fragment tekstu bez względu na wielkość liter; `{ exact: true }` wymusza dokładne dopasowanie. |
| **`data-testid`** (03) | specjalny atrybut dla testów, gdy rola i etykieta nie wystarczą. Lista: [aplikacja.md](aplikacja.md#elementy-ui-przydatne-w-testach). |
| **strict mode violation** (01) | locator pasuje do kilku elementów, a akcja potrzebuje jednego. Zawęź locator. |
| **raport, trace, tryb UI** (01) | raport HTML z wynikami; trace to nagranie przebiegu testu krok po kroku; tryb UI (`--ui`) to okno do uruchamiania i podglądu testów. |
| **Pick locator (celownik)** (01) | narzędzie w trybie UI: klikasz element, Playwright podpowiada locator. |
| **fixture** (02) | gotowe narzędzie lub dane, które Playwright przygotowuje dla testu przed startem i sprząta po nim, jak warunek wstępny przypadku testowego. Wbudowane: `page` (karta przeglądarki), `request` (wysyłanie żądań API bez przeglądarki). Zamawiasz je w `async ({ page, request }) => …`. Własne fixtures piszesz w module 06. |
| **hook: `beforeEach`, `afterEach`** (03, 05) | kroki wykonywane przed / po każdym teście w pliku: wspólne warunki wstępne i sprzątanie. |
| **projekt** (03) | zestaw testów z własnymi ustawieniami w `playwright.config.ts`, np. „testy admina”. `dependencies` = „najpierw uruchom ten inny projekt”. |
| **`storageState`** (03) | zapisany stan zalogowania (cookies) w pliku `.auth/*.json`. Testy startują od razu zalogowane. |
| **kontekst przeglądarki** (03) | osobne okno incognito: własne cookies, własny zalogowany użytkownik. `browser.newContext()` tworzy kolejny. |
| **`page.request` vs `request`** (03) | oba wysyłają żądania API. `page.request` dzieli cookies z kartą `page`. W projekcie ze `storageState` oba są zalogowane. |
| **`test.only`, `test.skip`, `test.fixme`** (05, 07) | `only` = uruchom tylko ten test (nie commituj tego!), `skip` = pomiń, `fixme` = pomiń, bo „do zrobienia”. |
| **mock, `page.route()`** (04) | podmiana odpowiedzi serwera w teście, jak reguła w Charles/Fiddlerze: „jeśli adres = X, odpowiedz Y”. `fulfill` = odpowiedz sam, `abort` = zerwij połączenie, `continue` = puść do serwera, `fetch` = pobierz prawdziwą odpowiedź i zmień ją. |
| **worker, `fullyParallel`** (05) | Playwright uruchamia testy równolegle w kilku procesach (workerach). Testy nie mogą więc zależeć od siebie nawzajem. |
| **Page Object (POM)** (06) | klasa, która zbiera wiedzę o jednym ekranie (locatory i czynności) w jednym miejscu, jak „mapa ekranu” w dokumentacji testów. |
| **flaky test** (05) | test niestabilny: raz przechodzi, raz nie, bez zmian w aplikacji. |

## Podejście do testów

| Pojęcie | Co to jest |
|---|---|
| **piramida testów** (02) | dużo szybkich testów API, mniej testów UI, najmniej długich testów E2E. |
| **E2E** (05) | test pełnego scenariusza biznesowego od początku do końca, jak test akceptacyjny. |
| **izolacja danych** (02, 05) | każdy test tworzy własne, unikalne dane i nie zależy od innych testów ani od kolejności. |
| **refaktor** (06) | zmiana budowy kodu bez zmiany tego, co robi. Testy przed i po muszą dawać ten sam wynik. |
| **asercja-strażnik** (06) | `expect` w kodzie przygotowania danych: przerywa test, gdy dane się nie utworzyły. To nie jest sprawdzenie wyniku biznesowego. |
