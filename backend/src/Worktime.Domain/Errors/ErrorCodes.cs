namespace Worktime.Domain.Errors;

public static class ErrorCodes
{
    public const string Required = "WYMAGANE_POLE";
    public const string InvalidDate = "ZLY_FORMAT_DATY";
    public const string InvalidBody = "NIEPOPRAWNE_ZADANIE";
    public const string NotFound = "NIE_ZNALEZIONO";

    public const string P1RegistryTaken = "P1_NUMER_EWIDENCYJNY_ZAJETY";
    public const string P2RcpCardTaken = "P2_NUMER_KARTY_ZAJETY";
    public const string P3FirstNameEmpty = "P3_IMIE_PUSTE";
    public const string P3LastNameEmpty = "P3_NAZWISKO_PUSTE";

    public const string R1EmployeeNotFound = "R1_PRACOWNIK_NIE_ISTNIEJE";
    public const string R2EmployeeInactive = "R2_PRACOWNIK_NIEAKTYWNY";
    public const string R3RealizationExists = "R3_REALIZACJA_JUZ_ISTNIEJE";
    public const string R4PlanEndNotAfterStart = "R4_PLAN_KONIEC_NIE_PO_POCZATKU";
    public const string R4ActualEndNotAfter = "R4_REALIZACJA_KONIEC_NIE_PO_POCZATKU";
    public const string R5ActualIncomplete = "R5_REALIZACJA_NIEPELNA";
    public const string R6DateRangeReversed = "R6_ZAKRES_DAT_ODWROCONY";
    public const string R7EmployeeInactive = "R7_PRACOWNIK_NIEAKTYWNY";
    public const string R8DateRangeTooLong = "R8_ZAKRES_ZA_DLUGI";
    public const string R9InvalidTime = "R9_ZLY_FORMAT_GODZINY";

    public const string I2EmptyFile = "I2_PUSTY_PLIK";
    public const string I2InvalidHeader = "I2_ZLY_NAGLOWEK";
    public const string I2InvalidEncoding = "I2_ZLE_KODOWANIE";
    public const string FileRequired = "BRAK_PLIKU";

    public const string U2Forbidden = "U2_BRAK_UPRAWNIEN";
    public const string U3Unauthenticated = "U3_NIEZALOGOWANY";
    public const string InvalidCredentials = "NIEPOPRAWNE_DANE_LOGOWANIA";
}
