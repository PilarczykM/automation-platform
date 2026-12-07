# Aplikacja szkoleniowa: pracownicy, realizacje i czas pracy

## Cel

Uproszczony model systemu do ewidencji czasu pracy pracowników tymczasowych. Służy jako środowisko treningowe do nauki automatyzacji testów i nie jest docelowym produktem. Reguły są celowo proste i jednoznaczne, żeby każdą dało się sprawdzić testem.

Backend i frontend są identyczne na wszystkich branchach szkoleniowych. Branche różnią się wyłącznie materiałem do nauki, testami i zadaniami.

Decyzje oznaczone wcześniej jako „propozycja” zostały przyjęte przy implementacji (R8 = 31 dni, osobny status `DUPLIKAT_W_PLIKU`, `409` dla konfliktów stanu, endpointy jak w szkicu). Doprecyzowania z implementacji są w sekcji 9.

---

## 1. Pojęcia

### Pracownik

Osoba, której czas pracy ewidencjonujemy.

- **Identyfikator** — nadaje system, unikalny.
- **Numer ewidencyjny** — wymagany, unikalny; wewnętrzny numer pracownika w ewidencji.
- **Numer karty RCP** — opcjonalny, unikalny; numer karty rejestratora czasu pracy.
- **Imię**, **Nazwisko** — wymagane, niepuste.
- **Aktywny** — tak/nie; nowy pracownik jest domyślnie aktywny.

Pracownika można dodać ręcznie, aktywować i dezaktywować. Dezaktywacja nie usuwa pracownika.

### Realizacja

Zaplanowana i faktycznie przepracowana zmiana jednego pracownika w jednym dniu.

- **Pracownik** — wymagany.
- **Data** — wymagana, jeden dzień kalendarzowy.
- **Plan od / Plan do** — godziny HH:mm, wymagane.
- **Realizacja od / Realizacja do** — godziny HH:mm, opcjonalne; uzupełniane ręcznie albo importem czasu pracy.
- **Komentarz** — opcjonalny.

Godziny nie mają własnej daty i zawsze należą do daty realizacji. Pracownik ma najwyżej jedną realizację danego dnia.

### Czas pracy (wpis RCP)

Faktyczne wejście i wyjście pracownika w danym dniu, zarejestrowane na karcie RCP. Wpis nie istnieje samodzielnie: zaimportowany czas pracy wypełnia pola „Realizacja od/do” w realizacji tego pracownika z tego dnia.

---

## 2. Operacje

1. Dodanie pracownika ręcznie.
2. Aktywacja / dezaktywacja pracownika.
3. Ręczne dodanie realizacji dla pracownika: pojedynczo albo dla zakresu dat od–do. Przy zakresie powstaje jedna realizacja na każdy dzień zakresu, z tymi samymi godzinami planu.
4. Edycja realizacji: godziny planu, godziny realizacji, komentarz.
5. Import realizacji z pliku CSV.
6. Import czasu pracy z pliku CSV.
7. Przegląd: lista pracowników (filtr aktywny/nieaktywny), lista realizacji (filtr po pracowniku i zakresie dat), historia importów z wynikiem dla każdego wiersza.

---

## 3. Reguły biznesowe

### Pracownik

- **P1.** Numer ewidencyjny jest unikalny. Duplikat odrzucamy.
- **P2.** Numer karty RCP, jeśli podany, jest unikalny. Duplikat odrzucamy.
- **P3.** Imię i nazwisko nie mogą być puste (także po usunięciu białych znaków).
- **P4.** Dezaktywacja nie usuwa ani nie zmienia danych pracownika.
- **P5.** Nieaktywnego pracownika można ponownie aktywować.
- **P6.** Numery ewidencyjne i numery kart porównujemy **bez rozróżniania wielkości liter i po przycięciu białych znaków**. `ABC1`, `abc1` i `ABC1 ` to duplikaty.

### Realizacja (ręcznie)

- **R1.** Nie można dodać realizacji dla nieistniejącego pracownika.
- **R2.** Nie można dodać realizacji dla nieaktywnego pracownika.
- **R3.** Pracownik może mieć tylko jedną realizację danego dnia; kolejną odrzucamy. Przy zakresie dat cała operacja się nie udaje, jeśli choć jeden dzień jest zajęty (żadna realizacja z zakresu nie powstaje).
- **R4.** „Plan do” musi być późniejsze niż „Plan od”, a „Realizacja do” późniejsze niż „Realizacja od”. Równe godziny są błędem. Zmian przechodzących przez północ nie obsługujemy.
- **R5.** „Realizacja od” i „Realizacja do” podaje się razem albo wcale. Przy edycji można wyczyścić oba pola naraz, ale nie jedno z nich. Nie może powstać sytuacja, w której pracownik zaczął pracę, ale jej nie skończył.
- **R6.** Zakres dat: „do” nie może być wcześniejsze niż „od”.
- **R7.** Realizacji nieaktywnego pracownika nie można edytować; można je tylko przeglądać.
- **R8.** Zakres dat obejmuje najwyżej **31 dni** (włącznie z pierwszym i ostatnim).
- **R9.** Godziny muszą mieć dokładnie format `HH:mm` w zakresie 00:00–23:59. `8:00`, `08:0`, `24:00` i `8.00` to błędny format.

### Import (oba rodzaje)

- **I1.** Plik przetwarzamy wiersz po wierszu. Poprawne wiersze zapisujemy, błędne pomijamy. Każdy wiersz dostaje dokładnie jeden status.
- **I2.** Plik pusty, bez nagłówka albo z błędnym nagłówkiem odrzucamy w całości. Nie przetwarzamy wtedy żadnego wiersza.
- **I3.** Import zapisujemy w historii: nazwa pliku, data, użytkownik, liczba wierszy OK, błędnych i pominiętych, a także status każdego wiersza.
- **I4.** Duplikaty w obrębie jednego pliku (ten sam klucz w dwóch lub więcej wierszach) backend ignoruje. Obowiązuje pierwsze wystąpienie, a kolejne dostają status `DUPLIKAT_W_PLIKU` i nie są zapisywane. Kluczem jest para numer + data (numer ewidencyjny dla realizacji, numer karty RCP dla czasu pracy). Osobny status zamiast cichego pominięcia pozwala sprawdzić to testem.

### Import realizacji

Kolumny: `NUMER_EWIDENCYJNY;DATA;PLAN_OD;PLAN_DO;KOMENTARZ`
(DATA w formacie `RRRR-MM-DD`, godziny w formacie `HH:mm`, KOMENTARZ opcjonalny).

- **IR1.** Pracownika szukamy po numerze ewidencyjnym (zgodnie z P6).
- **IR2.** W imporcie obowiązują te same reguły co przy ręcznym dodaniu (R1–R4, R9).

### Import czasu pracy

Kolumny: `NUMER_KARTY_RCP;DATA;WEJSCIE;WYJSCIE`

- **IC1.** Pracownika szukamy po numerze karty RCP (zgodnie z P6).
- **IC2.** Pracownik musi istnieć i być aktywny.
- **IC3.** Pracownik musi mieć realizację w tym dniu. Import uzupełnia istniejącą realizację i nigdy nie tworzy nowej.
- **IC4.** WYJSCIE musi być późniejsze niż WEJSCIE (zgodnie z R4 i R9).
- **IC5.** Jeśli realizacja ma już godziny realizacji, import je nadpisuje.

### Format pliku CSV

Celowo najprostszy możliwy, bez utrudnień:

- kodowanie UTF-8; znak BOM na początku pliku jest akceptowany i ignorowany (tak zapisuje Excel),
- separator `;`,
- pierwszy wiersz to nagłówek o dokładnie takich nazwach kolumn i w takiej kolejności,
- białe znaki wokół wartości są przycinane,
- puste linie (także na końcu pliku) są pomijane i nie dostają statusu,
- brak cudzysłowów i escapowania; wartości nie mogą zawierać średnika.

### Statusy wiersza importu

| Status | Kiedy |
|---|---|
| `OK` | wiersz zapisany |
| `BLEDNE_DANE` | brak wymaganej wartości, zły format daty lub godziny, koniec nie po początku |
| `PRACOWNIK_NIE_ISTNIEJE` | nie znaleziono pracownika po numerze ewidencyjnym albo numerze karty |
| `PRACOWNIK_NIEAKTYWNY` | pracownik istnieje, ale jest nieaktywny |
| `REALIZACJA_JUZ_ISTNIEJE` | import realizacji: pracownik ma już realizację tego dnia |
| `BRAK_REALIZACJI` | import czasu pracy: brak realizacji w tym dniu |
| `DUPLIKAT_W_PLIKU` | ten sam klucz wystąpił wcześniej w tym samym pliku |

Jeśli wiersz ma kilka błędów, zgłaszamy pierwszy według kolejności:

`DUPLIKAT_W_PLIKU` → `BLEDNE_DANE` → `PRACOWNIK_NIE_ISTNIEJE` → `PRACOWNIK_NIEAKTYWNY` → `REALIZACJA_JUZ_ISTNIEJE` / `BRAK_REALIZACJI`

---

## 4. Zależności (skrót)

- Brak pracownika → nie ma realizacji → nie ma czasu pracy.
- Nieaktywny pracownik blokuje nowe realizacje, import i edycję, ale jego dotychczasowe dane dalej są widoczne.

---

## 5. Co świadomie pominięto względem prawdziwego systemu

- Klienci, umowy, działy, stanowiska i zamówienia.
- Wiele zmian jednego pracownika w jednym dniu.
- Nieobecności i dni wolne.
- Akceptacja realizacji.
- Asynchroniczna aktywacja pracownika: w prawdziwym systemie stan przechodzi przez etapy „oczekuje na aktywację/dezaktywację”, tu zmienia się od razu.
- Asynchroniczny import: w prawdziwym systemie wynik trzeba odpytywać, tu dostajemy go w odpowiedzi.
- Zmiany przez północ.

### Co zmieniono celowo

- **Osobne statusy importu.** Prawdziwy system ma jeden status (`EMPLOYEE_RELATION_NOT_FOUND`) zarówno dla nieistniejącego, jak i nieaktywnego pracownika. Tu rozdzielamy je, żeby dało się przetestować każdą sytuację osobno.
- **Reguły dla ręcznego dodawania i IC3.** Reguły ręcznego dodawania oraz wymóg istniejącej realizacji przy imporcie czasu pracy są założeniem modelu szkoleniowego, a nie odwzorowaniem prawdziwego systemu.
- **Pracownik zamiast relacji.** W prawdziwym systemie „pracownik” to relacja pracownika z klientem, a jego stan ma cztery wartości. Tu to zwykły pracownik z polem aktywny tak/nie.

---

## 6. Użytkownicy i uprawnienia

Dwóch użytkowników zakładanych automatycznie przy starcie aplikacji:

| Login | Hasło | Rola | Uprawnienia |
|---|---|---|---|
| `admin` | `admin123` | ADMIN | wszystkie operacje |
| `viewer` | `viewer123` | VIEWER | tylko przegląd; brak jakichkolwiek operacji zapisu, w tym importów |

Hasła są jawne, bo to środowisko szkoleniowe.

- **U1.** Frontend ukrywa lub blokuje przyciski operacji, do których użytkownik nie ma uprawnień.
- **U2.** Backend **niezależnie od frontendu** odrzuca każdą operację zapisu użytkownika VIEWER kodem `403`. To celowy materiał szkoleniowy: test UI pokaże brak przycisku, ale dopiero test API sprawdzi, czy zabezpieczenie naprawdę działa.
- **U3.** Żądanie bez zalogowania zwraca `401`.

---

## 7. Założenia techniczne

### Stos

- Backend: **ASP.NET Core (.NET)**, JSON API.
- Frontend: **Angular** (SPA), serwowany przez nginx, który przekazuje `/api/*` do backendu.
- Baza: **PostgreSQL**.
- Uruchomienie: **Docker Compose**.
- Projekt testowy: **Playwright + TypeScript**.

### Czysta baza przy każdym starcie

- Postgres działa bez trwałego wolumenu (lub na `tmpfs`).
- Aplikacja przy starcie wykonuje migracje i zakłada dwóch użytkowników z sekcji 6.
- `docker compose down && docker compose up -d` zawsze daje identyczny stan początkowy.

### Endpoint resetu danych

`POST /api/test/reset` usuwa pracowników, realizacje i historię importów, pozostawiając użytkowników.

- Działa tylko przy `TRAINING_MODE=true`; w przeciwnym razie zwraca `404`.
- Dostępny tylko dla ADMIN.
- W materiałach dla testerów jest jasno oznaczony jako coś, czego w prawdziwych projektach **nie ma**. Przy okazji omawiamy, jak radzić sobie bez niego: unikalne dane w każdym teście i sprzątanie przez API.

### Uwierzytelnianie

Jedna sesja w cookie dla UI i API. Tester loguje się przez `POST /api/auth/login`, zapisuje `storageState` Playwrighta i używa go w testach UI.

### API i obsługa błędów

Aplikacja ma dwie warstwy korzystające z tej samej logiki biznesowej:

- **JSON API** pod `/api/*` — do testów API i przygotowania danych,
- **frontend SPA** — aplikacja Angular w przeglądarce, która pobiera i wysyła dane przez to samo JSON API.

Kody odpowiedzi odwzorowują standardowe środowiska:

| Kod | Kiedy |
|---|---|
| `200` / `201` | sukces / utworzenie zasobu |
| `400` | błąd walidacji (P3, R4–R6, R8, R9, I2) |
| `401` | brak zalogowania |
| `403` | brak uprawnień (U2) |
| `404` | zasób nie istnieje (także R1, gdy pracownik wskazany identyfikatorem) |
| `409` | konflikt stanu: duplikat (P1, P2, R3), operacja na nieaktywnym pracowniku (R2, R7) |

Import pliku, który przeszedł walidację I2, zwraca `200` z podsumowaniem, nawet jeśli część wierszy jest błędna. Wynik per wiersz jest w body.

Format błędu JSON (kod błędu odpowiada identyfikatorowi reguły, dzięki czemu testy mogą go jednoznacznie asertować):

```json
{
  "error": {
    "code": "R3_REALIZACJA_JUZ_ISTNIEJE",
    "message": "Pracownik ma już realizację w dniu 2026-10-01.",
    "field": "date"
  }
}
```

**Frontend zawsze wyświetla błąd zwrócony przez backend.** Przy odpowiedzi `4xx` użytkownik widzi komunikat (przy polu formularza albo w ogólnym obszarze komunikatów), a nie pustą lub niezmienioną stronę.

Przy `5xx` i braku połączenia z serwerem frontend pokazuje ogólny komunikat, a widok zostaje bez zmian.

### Endpointy

| Metoda | Ścieżka | Opis |
|---|---|---|
| POST | `/api/auth/login` | logowanie |
| POST | `/api/auth/logout` | wylogowanie |
| GET | `/api/auth/me` | aktualny użytkownik i rola |
| GET | `/api/employees?active=true\|false` | lista pracowników |
| POST | `/api/employees` | dodanie pracownika |
| GET | `/api/employees/{id}` | szczegóły pracownika |
| POST | `/api/employees/{id}/activate` | aktywacja |
| POST | `/api/employees/{id}/deactivate` | dezaktywacja |
| GET | `/api/realizations?employeeId=&from=&to=` | lista realizacji |
| POST | `/api/realizations` | dodanie realizacji (pojedynczo lub zakres `dateFrom`–`dateTo`) |
| PATCH | `/api/realizations/{id}` | edycja realizacji |
| POST | `/api/imports/realizations` | import realizacji (multipart) |
| POST | `/api/imports/work-time` | import czasu pracy (multipart) |
| GET | `/api/imports` | historia importów |
| GET | `/api/imports/{id}` | szczegóły importu ze statusami wierszy |
| POST | `/api/test/reset` | reset danych (tylko `TRAINING_MODE`) |

### Elementy UI przyjazne testom

- Poprawne role i etykiety (`<label for>`, `<button>`, nagłówki), żeby dało się ćwiczyć `getByRole` i `getByLabel`.
- `data-testid` tylko tam, gdzie role i etykiety nie wystarczą (np. wiersze tabel, komórki statusów importu).
- Komunikaty błędów i sukcesu w obszarze z `role="alert"` lub `role="status"`.
- Pełna lista `data-testid` i nazw przycisków w tabelach: [aplikacja.md](aplikacja.md#elementy-ui-przydatne-w-testach).

---

## 8. Branche szkoleniowe

Materiał szkolenia jest podzielony na moduły. Każdy moduł to para branchy: `NN-temat` (zadania) i `NN-temat-rozwiazanie` (rozwiązanie z wyjaśnieniem). Każdy kolejny moduł startuje z rozwiązania poprzedniego. Jak przechodzić między modułami, opisuje [praca z branchami](praca-z-branchami.md). Zasady utrzymania branchy są w [docs/utrzymanie.md](utrzymanie.md#branche-szkoleniowe).

---

## 9. Doprecyzowania z implementacji

Rozstrzygnięcia przypadków, których reguły nie opisywały wprost. Każde z nich jest przypięte testem.

### Import

- **Liczniki (I3):** wiersze `DUPLIKAT_W_PLIKU` liczymy jako *pominięte*, a wszystkie inne statusy różne od `OK` jako *błędne*.
- **Numer wiersza** to numer linii w pliku; nagłówek to linia 1, a puste linie też są liczone. Dzięki temu numer zgadza się z tym, co widać w edytorze.
- **Nagłówek** to pierwsza niepusta linia. Nazwy kolumn porównujemy po przycięciu białych znaków, z rozróżnieniem wielkości liter.
- **Plik odrzucony przez I2** (pusty, bez nagłówka, zły nagłówek) nie trafia do historii importów. Plik z samym nagłówkiem jest poprawny: trafia do historii z zerową liczbą wierszy.
- **Kodowanie:** plik, który nie jest poprawnym UTF-8, odrzucamy w całości (`400 I2_ZLE_KODOWANIE`).
- **Klucz duplikatu (I4)** to numer znormalizowany zgodnie z P6 i data po przycięciu, liczone *przed* walidacją wiersza. Pierwsze wystąpienie wygrywa, nawet jeśli samo dostało `BLEDNE_DANE`. Wiersz bez numeru lub bez daty nie ma klucza i nigdy nie jest duplikatem (dostaje `BLEDNE_DANE`).
- **KOMENTARZ:** wiersz importu realizacji może mieć 5 kolumn albo 4 (brak końcowego separatora = pusty komentarz). Każda inna liczba kolumn to `BLEDNE_DANE`.
- Import działa w jednej transakcji: wiersze i wpis historii zapisują się razem.

### Realizacje

- **Kolejność sprawdzeń przy ręcznym dodaniu:** najpierw walidacja danych (`400`), potem istnienie pracownika (R1, `404`), aktywność (R2, `409`) i zajętość dni (R3, `409`). Tak samo jak kolejność statusów importu.
- **Pojedynczo czy zakres:** `date` albo `dateFrom` + `dateTo`. Podanie obu to `400 NIEPOPRAWNE_ZADANIE`. Przy konflikcie R3 w zakresie komunikat wskazuje pierwszy zajęty dzień, a pole błędu to `dateFrom`.
- **Edycja (PATCH):** pole nieobecne zostaje bez zmian, `null` czyści wartość (dozwolone tylko dla pary „Realizacja od/do” i komentarza). Wynik łączymy z bieżącym stanem i walidujemy całość (R4, R5, R9). R7 sprawdzamy przed walidacją danych.
- Godziny i daty przycinamy z białych znaków przed walidacją formatu.

### API i UI

- `POST /api/realizations` zawsze zwraca tablicę utworzonych realizacji (1 element przy pojedynczym dodaniu).
- `POST /api/auth/logout` i `POST /api/test/reset` zwracają `204`.
- Niepoprawny identyfikator w ścieżce (np. `/api/employees/abc`) daje `404 NIE_ZNALEZIONO`. Nieznane pola w JSON dają `400 NIEPOPRAWNE_ZADANIE`.
- UI bez zalogowania: frontend przechodzi na `/login` (przy wejściu na stronę i gdy API zwróci `401`). Zalogowany użytkownik wchodzący na `/login` albo `/` trafia na `/employees`.
- Błąd formularza pokazujemy przy polu (`aria-invalid`, `aria-describedby`, `role="alert"`). Błąd niezwiązany z polem (np. `403`, `404` przy akcji w tabeli) trafia do obszaru `#messages` jako `role="alert"`. Sukces pokazujemy w `#messages` jako `role="status"`.
- Przy `5xx` i błędzie sieci UI pokazuje ogólny komunikat w `#messages` (materiał do modułu `04-mocki`).

