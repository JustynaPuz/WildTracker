# Katalog defektów wprowadzanych do WildTracker

Katalog jest podstawą eksperymentu: każdy defekt wprowadza się do kodu osobno (`python3 experiment/defekty.py apply <ID>`), uruchamia pełny zbiór testów regresyjnych bez przerywania na pierwszym niepowodzeniu, zapisuje, które testy zakończyły się niepowodzeniem, i przywraca kod (`defekty.py revert`). Z wyników powstaje macierz wykrywalności test × defekt.

## Zasady konstrukcji

- 80 defektów w 8 kategoriach po 10; kategorie odpowiadają obszarom aplikacji, a nie poziomom testów.
- Każdy defekt to jedna mała zmiana w jednym miejscu kodu (pole `find` występuje w pliku dokładnie raz), opisana w `defects.json`.
- Defekty wzorowano na typowych błędach wprowadzanych przez programistów; klasę zmiany przypisano wg Zhao i in. (2017): dane, obliczenia, interfejs, logika/sterowanie. Kategoria „Integracja frontendu z backendem” odpowiada defektom integracyjnym opisanym przez Gregora i in. (2025).
- Katalog przygotowano na podstawie kodu aplikacji i macierzy wymagań, **bez uruchamiania testów i bez wskazywania oczekiwanego poziomu wykrycia**, aby nie dopasowywać defektów do istniejącego zbioru testów. Poziom, na którym defekt zostanie wykryty, jest wynikiem eksperymentu.
- Każdy defekt pozwala na kompilację (sprawdzono: backend `dotnet build`, frontend `vite build` przy wszystkich defektach naraz); defekty, które nie kompilują się, byłyby wykrywane trywialnie przez sam build.
- Waga: krytyczny (bezpieczeństwo, utrata danych), poważny (główna funkcja działa błędnie), drobny (przypadek brzegowy, prezentacja).

## Podsumowanie

| Kategoria | Liczba | krytyczne | poważne | drobne |
|---|---|---|---|---|
| Logika biznesowa | 10 | 0 | 5 | 5 |
| Walidacja danych | 10 | 0 | 4 | 6 |
| Dostęp do bazy i trwałość danych | 10 | 0 | 5 | 5 |
| Uwierzytelnianie i autoryzacja | 10 | 9 | 1 | 0 |
| Obsługa żądań i odpowiedzi API | 10 | 0 | 3 | 7 |
| Logika frontendu | 10 | 1 | 6 | 3 |
| Interfejs użytkownika | 10 | 0 | 2 | 8 |
| Integracja frontendu z backendem | 10 | 1 | 8 | 1 |
| **Razem** | **80** | **11** | **34** | **35** |

Klasy wg Zhao i in.: logika/sterowanie 31, interfejs 22, dane 19, obliczenia 8.

Warstwy: frontend 22, aplikacja 16, API 14, infrastruktura 10, integracja 10, domena 8.

## Logika biznesowa

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-BL01 | Zatwierdzenie jest możliwe także dla zgłoszeń odrzuconych i zamkniętych (zła reguła przejścia) | `Domain/Entities/SightingReport.cs` | F12 | logika/sterowanie | poważny |
| D-BL02 | Zatwierdzenie ustawia status Resolved zamiast Verified | `Domain/Entities/SightingReport.cs` | F12 | dane | poważny |
| D-BL03 | Odrzucenie nie zmienia statusu zgłoszenia | `Domain/Entities/SightingReport.cs` | F12 | dane | poważny |
| D-BL04 | Zamknięcie jest możliwe dla zgłoszeń oczekujących (pominięcie weryfikacji) | `Domain/Entities/SightingReport.cs` | F12 | logika/sterowanie | poważny |
| D-BL05 | Data ostatniej obserwacji zwierzęcia cofa się do starszych zgłoszeń zamiast przesuwać do przodu | `Application/Services/SightingReportService.cs` | F08 | obliczenia | drobny |
| D-BL06 | Edycja zgłoszenia nie aktualizuje daty ostatniej obserwacji zwierzęcia | `Application/Services/SightingReportService.cs` | F08, F10 | logika/sterowanie | drobny |
| D-BL07 | Sprawdzenie unikalności identyfikatora pomija przycinanie spacji (duplikat wykrywa dopiero indeks w bazie) | `Application/Services/AnimalService.cs` | F05 | dane | drobny |
| D-BL08 | Łączna liczba zgłoszeń w statystykach pomija zgłoszenia zamknięte | `Application/Services/StatsService.cs` | F15 | obliczenia | drobny |
| D-BL09 | Statystyki miesięczne obcinają okno do 12 miesięcy zamiast 36 | `Application/Services/StatsService.cs` | F15 | obliczenia | drobny |
| D-BL10 | Aktywacja konta dezaktywuje użytkownika | `Application/Services/UserService.cs` | F17 | logika/sterowanie | poważny |

## Walidacja danych

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-VAL01 | Domena akceptuje szerokość geograficzną do 180° | `Domain/ValueObjects/Coordinates.cs` | F09, F10 | logika/sterowanie | drobny |
| D-VAL02 | Domena odrzuca poprawne ujemne długości geograficzne (półkula zachodnia) | `Domain/ValueObjects/Coordinates.cs` | F09, F10 | logika/sterowanie | poważny |
| D-VAL03 | Tworzenie zgłoszenia akceptuje datę obserwacji z przyszłości | `Application/Validators/SightingReportValidators.cs` | F09 | logika/sterowanie | drobny |
| D-VAL04 | Edycja zgłoszenia akceptuje datę obserwacji z przyszłości | `Application/Validators/SightingReportValidators.cs` | F10 | logika/sterowanie | drobny |
| D-VAL05 | Rejestracja akceptuje hasło krótsze niż 8 znaków | `Application/Validators/AuthValidators.cs` | F01 | dane | poważny |
| D-VAL06 | Brak walidacji pustego identyfikatora zwierzęcia (błąd wychodzi dopiero z domeny jako 500) | `Application/Validators/AnimalValidators.cs` | F05, N2 | logika/sterowanie | drobny |
| D-VAL07 | Domena ogranicza nazwę regionu do 10 znaków zamiast 100 | `Domain/ValueObjects/LocationDetails.cs` | F09, F10 | dane | poważny |
| D-VAL08 | Pola wymagane przyjmują wartości złożone z samych spacji | `Domain/Common/DomainGuard.cs` | F01, F05, F06, F14 | logika/sterowanie | drobny |
| D-VAL09 | Zmiana roli przyjmuje nieistniejącą wartość roli | `Application/Validators/UserValidators.cs` | F17 | logika/sterowanie | poważny |
| D-VAL10 | Formularz rejestracji nie sprawdza zgodności hasła i jego powtórzenia | `frontend/src/pages/RegisterPage.jsx` | F01 | logika/sterowanie | drobny |

## Dostęp do bazy i trwałość danych

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-DB01 | Wyszukiwanie zwierząt pomija identyfikator | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | logika/sterowanie | drobny |
| D-DB02 | Wyniki wyszukiwania zwierząt w odwrotnej kolejności alfabetycznej | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | dane | drobny |
| D-DB03 | Stronicowanie zwierząt pomija pierwszą stronę wyników (błąd o jeden) | `Infrastructure/Persistence/Repositories/AnimalRepository.cs` | F04 | obliczenia | poważny |
| D-DB04 | Górna granica zakresu dat zgłoszeń jest wyłączna zamiast włącznej | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11 | logika/sterowanie | drobny |
| D-DB05 | Filtr statusu zawsze dołącza zgłoszenia oczekujące | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11, F16 | logika/sterowanie | poważny |
| D-DB06 | Zgłoszenia sortowane od najstarszych zamiast od najnowszych | `Infrastructure/Persistence/Repositories/SightingReportRepository.cs` | F11, F15 | dane | poważny |
| D-DB07 | Wyszukiwanie użytkownika po e-mailu rozróżnia wielkość liter (logowanie wielkimi literami nie działa) | `Infrastructure/Persistence/Repositories/AppUserRepository.cs` | F01, F02 | dane | poważny |
| D-DB08 | Notatki zwracane od najnowszych zamiast w kolejności dodania | `Infrastructure/Persistence/Repositories/ObservationNoteRepository.cs` | F14 | dane | drobny |
| D-DB09 | Usunięcie zgłoszenia z notatkami kończy się błędem klucza obcego zamiast usunięciem notatek | `Infrastructure/Persistence/Configurations/SightingReportConfiguration.cs` | F13, F14, N3 | interfejs | poważny |
| D-DB10 | Brak unikalnego indeksu na identyfikatorze zwierzęcia | `Infrastructure/Persistence/Configurations/AnimalConfiguration.cs` | F05, N3 | dane | drobny |

## Uwierzytelnianie i autoryzacja

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-AUTH01 | Ranger może usuwać zgłoszenia | `Api/Controllers/SightingReportController.cs` | F13, N1 | interfejs | krytyczny |
| D-AUTH02 | Ranger może usuwać zwierzęta | `Api/Controllers/AnimalController.cs` | F07, N1 | interfejs | krytyczny |
| D-AUTH03 | Ranger może usuwać notatki | `Api/Controllers/ObservationNoteController.cs` | F14, N1 | interfejs | krytyczny |
| D-AUTH04 | Viewer może tworzyć zgłoszenia | `Api/Controllers/SightingReportController.cs` | F09, N1 | interfejs | krytyczny |
| D-AUTH05 | Każdy zalogowany użytkownik może zarządzać kontami i rolami | `Api/Controllers/UsersController.cs` | F17, N1 | interfejs | krytyczny |
| D-AUTH06 | Dezaktywowany użytkownik może się zalogować | `Application/Services/AuthService.cs` | F02, F17 | logika/sterowanie | krytyczny |
| D-AUTH07 | Konto administratora loguje się z dowolnym hasłem | `Application/Services/AuthService.cs` | F02 | logika/sterowanie | krytyczny |
| D-AUTH08 | API akceptuje wygasłe tokeny JWT | `Api/Program.cs` | F03 | logika/sterowanie | krytyczny |
| D-AUTH09 | Nowo zarejestrowane konto otrzymuje rolę Ranger zamiast Viewer | `Application/Services/AuthService.cs` | F01, N1 | dane | krytyczny |
| D-AUTH10 | Strona zarządzania użytkownikami dostępna w interfejsie dla każdego zalogowanego | `frontend/src/components/AdminRoute.jsx` | F17, N1 | logika/sterowanie | poważny |

## Obsługa żądań i odpowiedzi API

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-API01 | Brak zasobu zwracany jako 400 zamiast 404 | `Api/Middleware/ExceptionHandlingMiddleware.cs` | N2 | interfejs | poważny |
| D-API02 | Konflikt (duplikat, niedozwolone przejście statusu) zwracany jako 400 zamiast 409 | `Api/Middleware/ExceptionHandlingMiddleware.cs` | N2, F05, F12 | interfejs | poważny |
| D-API03 | Błędy walidacji zwracane z kodem 422 zamiast 400 | `Api/Middleware/ExceptionHandlingMiddleware.cs` | N2 | interfejs | drobny |
| D-API04 | Utworzenie zwierzęcia zwraca 200 bez nagłówka Location zamiast 201 | `Api/Controllers/AnimalController.cs` | F05, N2 | interfejs | drobny |
| D-API05 | Link HATEOAS "resolve" oferowany dla zgłoszeń oczekujących zamiast zatwierdzonych | `Api/Controllers/SightingReportController.cs` | F12, N2 | interfejs | drobny |
| D-API06 | Link do następnej strony zgłoszeń przeskakuje jedną stronę | `Api/Controllers/SightingReportController.cs` | F11, N2 | obliczenia | drobny |
| D-API07 | Trasa ruchu zwierzęcia domyślnie zwraca tylko jedną obserwację | `Api/Controllers/AnimalController.cs` | F08 | dane | poważny |
| D-API08 | Parametr months w statystykach miesięcznych jest ignorowany | `Api/Controllers/StatsController.cs` | F15 | interfejs | drobny |
| D-API09 | Metadane stronicowania zgłoszeń podają surowe zamiast znormalizowanych wartości strony | `Application/Services/SightingReportService.cs` | F11, N2 | interfejs | drobny |
| D-API10 | Odpowiedź API zgłoszenia nie zawiera nadleśnictwa | `Application/Mappers/SightingReportMapper.cs` | F09, F11 | dane | drobny |

## Logika frontendu

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-FE01 | Widok zgłoszeń traktuje Viewera jak użytkownika z prawem zapisu | `frontend/src/pages/ReportsPage.jsx` | N1, F09, F10, F12 | logika/sterowanie | poważny |
| D-FE02 | Widok zwierząt traktuje Rangera jak administratora | `frontend/src/pages/AnimalsPage.jsx` | N1, F07 | logika/sterowanie | poważny |
| D-FE03 | Filtr „do daty” pomija zgłoszenia z ostatniego dnia zakresu | `frontend/src/pages/ReportsPage.jsx` | F11 | obliczenia | drobny |
| D-FE04 | Zmiana filtra statusu nie wraca do pierwszej strony wyników | `frontend/src/pages/ReportsPage.jsx` | F11 | logika/sterowanie | drobny |
| D-FE05 | Liczba stron zgłoszeń zaokrąglana w dół (ostatnia niepełna strona niedostępna) | `frontend/src/pages/ReportsPage.jsx` | F11 | obliczenia | poważny |
| D-FE06 | Filtr stanu zdrowia zwierząt jest ignorowany | `frontend/src/pages/AnimalsPage.jsx` | F04 | logika/sterowanie | poważny |
| D-FE07 | Filtr statusu na mapie jest ignorowany | `frontend/src/pages/MapPage.jsx` | F16 | logika/sterowanie | poważny |
| D-FE08 | Pulpit pokazuje drugą zamiast pierwszej piątki ostatnich obserwacji | `frontend/src/pages/DashboardPage.jsx` | F15 | obliczenia | drobny |
| D-FE09 | Wylogowanie nie usuwa tokenu z pamięci przeglądarki | `frontend/src/context/AuthContext.jsx` | F02 | dane | krytyczny |
| D-FE10 | Zapis edycji zwierzęcia kasuje jego opis | `frontend/src/pages/AnimalsPage.jsx` | F06 | dane | poważny |

## Interfejs użytkownika

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-UI01 | Przyciski Approve/Reject widoczne także dla zgłoszeń zatwierdzonych i odrzuconych | `frontend/src/pages/ReportsPage.jsx` | F12 | logika/sterowanie | drobny |
| D-UI02 | Przycisk Resolve nie pojawia się dla zgłoszeń zatwierdzonych | `frontend/src/pages/ReportsPage.jsx` | F12 | logika/sterowanie | poważny |
| D-UI03 | Przycisk usuwania notatki widoczny dla Rangera | `frontend/src/pages/ReportsPage.jsx` | F14, N1 | logika/sterowanie | drobny |
| D-UI04 | Pole dodawania notatki widoczne dla Viewera | `frontend/src/pages/ReportsPage.jsx` | F14, N1 | logika/sterowanie | drobny |
| D-UI05 | Lista zgłoszeń pokazuje identyfikator zamiast nazwy zwierzęcia | `frontend/src/pages/ReportsPage.jsx` | F11 | dane | drobny |
| D-UI06 | Link „Users” w menu widoczny dla wszystkich ról | `frontend/src/components/Layout.jsx` | F17, N1 | logika/sterowanie | drobny |
| D-UI07 | Karta „Pending” w statystykach pokazuje liczbę zatwierdzonych zgłoszeń | `frontend/src/pages/StatsPage.jsx` | F15 | dane | drobny |
| D-UI08 | Przycisk usuwania zwierzęcia widoczny dla Rangera | `frontend/src/pages/AnimalsPage.jsx` | F07, N1 | logika/sterowanie | drobny |
| D-UI09 | Status konta w panelu użytkowników wyświetlany odwrotnie | `frontend/src/pages/UsersPage.jsx` | F17 | logika/sterowanie | poważny |
| D-UI10 | Nagłówek pokazuje imię zamiast roli zalogowanego użytkownika | `frontend/src/components/Layout.jsx` | F02 | dane | drobny |

## Integracja frontendu z backendem

| ID | Opis | Plik | Wymagania | Klasa | Waga |
|---|---|---|---|---|---|
| D-INT01 | Frontend wywołuje nieistniejący punkt końcowy zatwierdzania | `frontend/src/api/reports.js` | F12 | interfejs | poważny |
| D-INT02 | Edycja notatki wysyła POST zamiast PUT | `frontend/src/api/notes.js` | F14 | interfejs | poważny |
| D-INT03 | Trasa ruchu pobierana ze złego adresu | `frontend/src/api/animals.js` | F08 | interfejs | poważny |
| D-INT04 | Nagłówek Authorization bez schematu Bearer | `frontend/src/api/client.js` | F02, F03 | interfejs | krytyczny |
| D-INT05 | Czas obserwacji wysyłany jako czas lokalny bez strefy (przesunięcie o różnicę stref; zależne od strefy czasowej środowiska) | `frontend/src/pages/ReportsPage.jsx` | F09 | dane | poważny |
| D-INT06 | Zmiana roli wysyła pole o złej nazwie (rola nie jest zmieniana zgodnie z wyborem) | `frontend/src/pages/UsersPage.jsx` | F17 | interfejs | poważny |
| D-INT07 | Wyszukiwanie zgłoszeń po zwierzęciu wysyła parametr, którego API nie zna | `frontend/src/pages/ReportsPage.jsx` | F11 | interfejs | poważny |
| D-INT08 | Lista zwierząt wysyła parametr rozmiaru strony pod złą nazwą (niezgodne stronicowanie) | `frontend/src/pages/AnimalsPage.jsx` | F04 | interfejs | drobny |
| D-INT09 | Frontend odczytuje statystyki wg gatunku ze złego pola odpowiedzi | `frontend/src/api/stats.js` | F15 | interfejs | poważny |
| D-INT10 | Wygasła lub nieważna sesja (401) nie przekierowuje do logowania | `frontend/src/api/client.js` | F03 | interfejs | poważny |
