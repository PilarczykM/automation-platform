# Macierz pokrycia reguł testami

Każda reguła ze [specyfikacji](specyfikacja-aplikacji.md) ma testy na kilku poziomach. Nazwy testów albo przypadków `[Theory]` zawierają identyfikator reguły, więc `dotnet test backend/Worktime.slnx --filter "DisplayName~R3"` uruchamia wszystkie testy danej reguły (`DisplayName` obejmuje też argumenty przypadków, np. `CreateRealization_Errors(name: "R3", …)`; filtr `FullyQualifiedName~R3` by ich nie złapał).

Warstwy: **D** domena (`backend/tests/Worktime.Domain.Tests`), **A** serwisy aplikacji na fake'ach w pamięci (`backend/tests/Worktime.Application.Tests`, fake'i w `backend/tests/Worktime.Testing/Fakes`), **K** kontrakt repozytorium (`backend/tests/Worktime.Testing/Contract/RepositoryContract.cs`) uruchamiany na fake'ach (`InMemoryRepositoryContractTests`) i na PostgreSQL przez Testcontainers (`Worktime.Infrastructure.Tests`, `make test-integration`), **H** HTTP, czyli JSON API na TestServerze (`backend/tests/Worktime.Api.Tests`), **E** Playwright, testy dymne zespołu (`e2e/smoke/tests`). Widoki renderowane po stronie serwera już nie istnieją, więc interfejs Angulara pokrywa tylko kolumna E.

| Reguła | D | A | K | H | E |
|---|---|---|---|---|---|
| P1 unikalny numer ewidencyjny | | `Create_P1_P6_*`, `Create_RepositoryUniqueViolationIsMappedToConflict` | `Employees_DuplicateRegistryKeyThrows` | `CreateEmployee_Errors` (P1) | `employees.spec.ts` P1 |
| P2 unikalny numer karty RCP | | `Create_P2_P6_*` | `Employees_DuplicateCardKeyThrows`, `Employees_ManyWithoutCard` | `CreateEmployee_Errors` (P2) | |
| P3 imię i nazwisko niepuste | `EmployeeTests.Create_P3_NamesCannotBeBlank` | `Create_P3_*` | `CHECK` w schemacie | `CreateEmployee_Errors` (P3 imię, P3 nazwisko) | |
| P4 dezaktywacja nie zmienia danych | `DeactivateAndActivate_P4_P5_OnlyToggleFlag` | `Deactivate_P4_KeepsDataAndActivate_P5_Restores` | `Employees_UpdateSavesActivity` | `ActivateDeactivate_P4_P5` | `employees.spec.ts` P4 |
| P5 ponowna aktywacja | jw. | jw. | | jw. | |
| P6 porównanie bez wielkości liter i po trim | `NumberKey_P6_*`, `Numbers_ExposeNormalizedKey` | `*_P1_P6_*`, `*_P2_P6_*`, `Realizations_IR1_FindsEmployeeByRegistryNumberP6` | `Employees_FindByKeysUsesP6Key` | `CreateEmployee_Errors` (P1, `abc1 `) | `employees.spec.ts` P1 |
| R1 pracownik musi istnieć | | `Create_R1_*`, `Create_ValidationBeforeR1` | FK w schemacie | `CreateRealization_Errors` (R1, 404) | |
| R2 pracownik aktywny | | `Create_R2_*` | | `CreateRealization_Errors` (R2, 409) | |
| R3 jedna realizacja dziennie, zakres atomowy | | `Create_R3_*`, `Create_RangeIsAtomicOnMidwayFailure` | `Realizations_SecondOnSameDayThrows`, `Tx_ErrorRollsBack` | `CreateRealization_Errors` (R3, R3 zakres) | |
| R4 koniec po początku | `TimeRange_R4_*`, `ParsePlan_Errors`, `ParseActual_Errors`, `Edit_R4_*` | `Create_InputValidation` (przypadek R4) | `CHECK` w schemacie | `CreateRealization_Errors` (R4) | |
| R5 realizacja od/do razem albo wcale | `ParseActual_*`, `Edit_R5_*` | `Edit_R5_*`, `Create_InputValidation` (przypadek R5) | `PostgresSchemaTests.SchemaRejectsHalfFilledActual` (tylko PostgreSQL) | `PatchRealization` (`null`), `CreateRealization_Errors` (R5) | `realizations.spec.ts` |
| R6 zakres „do” ≥ „od” | `DateRange_R6_*` | `Create_R6_*` | | `CreateRealization_Errors` (R6) | |
| R7 brak edycji dla nieaktywnego | | `Edit_R7_*` | | `PatchRealization_R7_*` | |
| R8 zakres najwyżej 31 dni | `DateRange_R8_*` | `Create_R8_*` | | `CreateRealization_Errors` (R8) | |
| R9 format HH:mm | `TimeOfDayTests.Parse_R9_*` | `Create_InputValidation` (przypadek R9) | | `CreateRealization_Errors` (R9) | |
| I1 wiersz po wierszu, jeden status | `CsvTests.*` | `Realizations_I1_*` | | `ImportRealizations_ReturnsSummaryAndRows` | `imports.spec.ts` |
| I2 pusty plik / zły nagłówek | `CsvTests.I2_*` | `Realizations_I2_*` (nic nie trafia do historii), `WorkTime_I2_*` | | `Import_I2_Errors` | `imports.spec.ts` I2 |
| I3 historia importów | `ImportTests.I3_*` | `ImportServiceTests.I3_*` | `Imports_*` | `ImportRealizations_ReturnsSummaryAndRows`, `ImportWithoutDataRows_OmitsRows` | `imports.spec.ts` |
| I4 duplikat w pliku | `DeduplicatorTests.I4_*` | `Realizations_StatusPrecedence`, `Realizations_IR2_StatusesPerRule` | | `ImportRealizations_ReturnsSummaryAndRows` | `imports.spec.ts` |
| IR1 szukanie po numerze ewidencyjnym | | `Realizations_IR1_*` | | | `imports.spec.ts` |
| IR2 reguły R1–R4, R9 w imporcie | `RowsTests.Realization_InvalidData` | `Realizations_IR2_StatusesPerRule` | | | |
| IC1 szukanie po numerze karty | | `WorkTime_StatusesPerRule`, `WorkTime_FillsActual*` | | `ImportWorkTime` | |
| IC2 pracownik istnieje i aktywny | | `WorkTime_StatusesPerRule` | | | |
| IC3 tylko istniejąca realizacja | | `WorkTime_StatusesPerRule` (brak nowych realizacji) | | | |
| IC4 wyjście po wejściu | `RowsTests.WorkTime_InvalidData` | `WorkTime_StatusesPerRule` | | | |
| IC5 nadpisanie godzin | `ApplyWorkTime_IC5_*` | `WorkTime_IC5_*` | | | |
| Kolejność statusów | | `Realizations_StatusPrecedence`, `WorkTime_StatusPrecedence` | | | |
| U1 UI ukrywa operacje | | | | | `employees.viewer.spec.ts` |
| U2 backend: 403 dla VIEWER | `UserTests.U2_OnlyAdminCanWrite` | | | `Routes_U2_ViewerGets403OnEveryWriteRoute`, `Routes_EveryNonGetRouteRequiresWriteAccess` | `auth-api.spec.ts` U2 |
| U3 brak logowania: 401 | | | | `Routes_U3_*`, `Me_U3_*` | `auth-api.spec.ts` U3 |
| Reset tylko w `TRAINING_MODE` | | `Reset_DelegatesToResetter` | `Reset_ClearsDomainDataAndKeepsUsers` | `Reset_*` | |
| Format błędu JSON | | | | `WriteError_UsesSpecFormat`, `UnknownApiPathOrMethodIsJson404`, `Response.ErrorCode` w każdym teście API | |
| Czysta architektura | `LayerDependencyTests.*` (`Worktime.ArchitectureTests`) | | | | |
