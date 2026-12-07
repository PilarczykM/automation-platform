# Worktime QA Dojo

Repozytorium szkoleniowe do nauki automatyzacji testów w **Playwright + TypeScript**. Jest przeznaczone dla testerów manualnych, którzy zaczynają przygodę z automatyzacją. Nie musisz umieć programować: wszystko, czego potrzebujesz, wyjaśniamy po drodze.

Testujemy uproszczoną aplikację do ewidencji czasu pracy: pracownicy, realizacje (zaplanowane i przepracowane zmiany) oraz importy plików CSV. Odwzorowuje ona fragment projektu Worktime.

## Jak zacząć

Materiał jest podzielony na moduły. Każdy moduł to osobny branch z instrukcją w `README.md`, zadaniami i miejscem na Twoje testy.

Otwórz terminal (macOS: Cmd+Spacja → wpisz „Terminal” → Enter) i wpisz:

```bash
git clone https://gitlab.dta-iam-wt.randstad.pl/marcin.pilarczyk/worktime-qa-dojo.git
cd worktime-qa-dojo
git branch -r | grep -v HEAD | sed 's|^ *origin/||' | xargs -I{} git branch -q --track {} origin/{} 2>/dev/null
git switch 00-srodowisko
```

Środkowe polecenie tworzy lokalne kopie wszystkich branchy modułów. Bez niego polecenia z instrukcji, takie jak `git diff 01-pierwszy-test..01-pierwszy-test-rozwiazanie`, kończą się błędem „ambiguous argument”. Wystarczy wpisać je raz, zaraz po klonowaniu.

Nie masz jeszcze gita, terminala ani edytora? Moduł `00-srodowisko` zaczyna się od sekcji „Zanim zaczniesz”, która prowadzi przez instalację krok po kroku. Jego README możesz przeczytać w GitLabie: wybierz branch `00-srodowisko` na liście branchy.

| Moduł | Czego się uczysz |
|---|---|
| `00-srodowisko` | Docker i Docker Compose: jak uruchomić aplikację i co robi każdy plik |
| `01-pierwszy-test` | pierwszy test UI bez logowania, raport, tryb UI, celowe zepsucie testu |
| `02-api` | testy API: dlaczego są ważne i dużo szybsze od testów przez przeglądarkę |
| `03-storagestate` | logowanie raz dla wielu testów, dwie role użytkowników |
| `04-mocki` | podmiana odpowiedzi serwera i czego mock nie wykryje |
| `05-e2e` | jedno pełne flow biznesowe od przygotowania danych do sprzątania |
| `06-refaktor` | Page Object Model i fixtures jako odpowiedź na duplikację |
| `07-code-review` | przegląd kodu testów ręcznie i z pomocą AI |

Każdy moduł ma dwa branche:

- `NN-temat` zawiera zadania do wykonania,
- `NN-temat-rozwiazanie` zawiera propozycję rozwiązania z wyjaśnieniem.

Każdy moduł startuje z rozwiązania poprzedniego. Swoją pracę zapisuj na własnym branchu (`moje/NN-temat`), żeby jej nie zgubić przy przejściu do kolejnego modułu. Jak to zrobić, opisuje [praca z branchami](docs/praca-z-branchami.md).

Podgląd rozwiązania: `git diff 01-pierwszy-test..01-pierwszy-test-rozwiazanie`.

## Mentor AI

Jeśli korzystasz z [Claude Code](https://code.claude.com/docs), w tym repozytorium działa on jako mentor. Nie rozwiązuje zadań za Ciebie: dopytuje, co już sprawdziłeś, naprowadza i podpowiada, gdzie szukać. Gdy napiszesz „nie rozumiem”, wytłumaczy zadanie razem z kodem, a potem da Ci małą zmianę do zrobienia samodzielnie.

Komendy (wpisz `/` w Claude Code):

- `/podpowiedz`: jedna podpowiedź do zadania, mocniejsza przy każdym kolejnym użyciu,
- `/quiz`: kilka pytań sprawdzających, czy rozumiesz bieżący moduł,
- `/sprawdz-moj-test`: przegląd Twojego testu; mentor wskaże problemy, ale poprawki zostawi Tobie.

## Dokumentacja

- [docs/praca-z-branchami.md](docs/praca-z-branchami.md): przechodzenie między modułami, zapisywanie pracy, porównanie z rozwiązaniem, merge request.
- [docs/slowniczek.md](docs/slowniczek.md): pojęcia ze szkolenia z odniesieniem do testów manualnych. Zajrzyj tam, gdy trafisz na nieznane słowo.
- [docs/aplikacja.md](docs/aplikacja.md): uruchomienie, konta, API, kody błędów i elementy UI przydatne w testach.
- [docs/specyfikacja-aplikacji.md](docs/specyfikacja-aplikacji.md): reguły biznesowe (P1, R3…), które sprawdzają testy. To Twoja „dokumentacja wymagań”.
- [docs/utrzymanie.md](docs/utrzymanie.md): dla opiekunów repozytorium (architektura, TDD, propagacja branchy).
