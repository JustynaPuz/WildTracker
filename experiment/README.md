# Eksperyment: dobór testów regresyjnych

Narzędzia i dane do eksperymentu z pracy magisterskiej (porównanie wariantów zbioru testów).

| Plik | Opis |
|---|---|
| `wyodrebnij_testy.py` | Lista wszystkich testów z poziomem (unit, integration, api, ui, e2e) i liczbą przypadków → `tests.json` |
| `mapuj_wymagania.py` | Przypisanie testów do wymagań F01–F17, N1–N3 → `testy-wymagania.csv`, `macierz.json` i tabela w Markdown |
| `macierz-wymagan.md` | Macierz wymagań × poziomów testów (liczba przypadków testowych) |
| `defects.json` | Katalog 80 defektów (8 kategorii × 10): plik, zmiana kodu, opis, wymagania, klasa, waga |
| `katalog-defektow.md` | Czytelna wersja katalogu z zasadami jego konstrukcji |
| `defekty.py` | Wprowadzanie jednego defektu do kodu i przywracanie oryginału |
| `buduj_warianty.py` | Skład wariantów W1–W5: wszystkie testy poziomów dominujących + zachłanne uzupełnienie do pokrycia 20/20 wymagań → `warianty/W*.json`, `warianty/sklad-wariantow.md` |
| `warianty.json` | Badane warianty zbioru testów (W0–W6): poziomy testów lub lista wybranych testów (`"*"` = cały poziom) |
| `wykrywalnosc.py` | Pomiar wykrywalności: każdy defekt osobno, pełny zbiór testów, wynik każdego testu |
| `macierz_wykrywalnosci.py` | Macierz test × defekt, czasy testów, skuteczność i pokrycie wymagań wariantów |
| `wariant.py` | Argumenty uruchomienia testów wariantu (dla workflow `eksperyment-czas.yml`) |
| `pomiary_czasu.py` | Powtarzane pomiary czasu regresji wariantów w GitHub Actions i ich analiza |
| `dobor_testow.py` | Dobór testów (wariant W6): ILP, metoda zachłanna i heurystyka dwuetapowa, walidacja krzyżowa, front Pareto |
| `wyniki_latex.py` | Tabele LaTeX, wykresy pgfplots i makra z wartościami do rozdziału 6 pracy |
| `wspolne.py` | Wspólne funkcje: identyfikatory testów, poziomy, odczyt raportów TRX i Playwright |

Odtworzenie (z katalogu głównego repozytorium):

```bash
python3 experiment/wyodrebnij_testy.py
python3 experiment/mapuj_wymagania.py > experiment/macierz-wymagan.md
python3 experiment/buduj_warianty.py
```

Przypisanie odbywa się regułami (plik testu + słowa kluczowe w nazwie), więc po dodaniu nowych testów
warto przejrzeć `testy-wymagania.csv` i w razie potrzeby poprawić reguły.

Wprowadzanie defektów (zawsze po jednym; przed kolejnym `revert`):

```bash
python3 experiment/defekty.py check          # czy katalog pasuje do aktualnego kodu
python3 experiment/defekty.py apply D-BL01   # wprowadza defekt
python3 experiment/defekty.py revert         # przywraca oryginalny plik
```

## Przebieg eksperymentu

> Pliki workflow eksperymentu leżą w `experiment/workflows/`. Przed pierwszym użyciem w GitHub Actions
> skopiuj je do `.github/workflows/`: `cp experiment/workflows/*.yml .github/workflows/`

1. **Wykrywalność defektów** (lokalnie albo w GitHub Actions):

   ```bash
   cd Tests/WildTracker.UI.Tests && npm ci && npx playwright install chromium && cd ../..
   python3 experiment/wykrywalnosc.py bazowy --powtorzenia 3   # kod bez defektu, wykrywa niestabilne testy
   python3 experiment/wykrywalnosc.py defekty                  # 80 defektów po kolei; można przerwać i wznowić
   python3 experiment/wykrywalnosc.py stan
   python3 experiment/macierz_wykrywalnosci.py                 # wyniki/macierz-wykrywalnosci.csv i podsumowanie
   ```

   To samo w GitHub Actions (równolegle, ok. 20 defektów naraz): workflow **Eksperyment - wykrywalność
   defektów** (`eksperyment-wykrywalnosc.yml`); wyniki w artefakcie `macierz-wykrywalnosci`.
   Lokalnie potrzebne są .NET SDK, Docker i Node; jedno uruchomienie trwa kilka minut, więc cała seria kilka godzin.

2. **Wariant W6**: lista testów wyznaczona algorytmem na podstawie macierzy wykrywalności i czasów W0
   (najpierw zmierz W0 w kroku 3, bo z jego czasów wyznaczane są narzuty zadań):

   ```bash
   pip install scipy numpy
   python3 experiment/pomiary_czasu.py uruchom --warianty W0 --powtorzenia 25
   python3 experiment/dobor_testow.py              # wyniki/dobor-testow.md i wyniki/W6-testy.json
   ```

   Plik `wyniki/W6-testy.json` trzeba zatwierdzić w repozytorium przed pomiarem czasu W6.

3. **Czas regresji** każdego wariantu w GitHub Actions (workflow `eksperyment-czas.yml` musi być w gałęzi domyślnej,
   potrzebny jest zalogowany `gh`):

   ```bash
   python3 experiment/pomiary_czasu.py uruchom --powtorzenia 25
   python3 experiment/pomiary_czasu.py analiza                 # wyniki/czas-podsumowanie.md, wyniki/czas.csv
   ```

Identyfikatory testów: dla .NET `<klasa>.<metoda>` (przypadki `[TestCase]` jednej metody liczone razem),
dla Playwright `<plik> › <describe> › <tytuł>`. Test wykrywa defekt, jeśli przechodzi we wszystkich
uruchomieniach bez defektu i zawodzi we wszystkich uruchomieniach z defektem.

4. **Tabele i wykresy do pracy** (po krokach 1–3):

   ```bash
   python3 experiment/wyniki_latex.py --out ~/Desktop/OKNO/Magisterska/Latex/EE-dyplom/wyniki
   ```
