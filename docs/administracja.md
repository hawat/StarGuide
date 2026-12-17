# Instrukcja administratora

[Spis dokumentacji](README.md) · [Budowa i instalacja](../README.md) · [Architektura](architektura.md)

Polecenia poniżej wykonuj w Ubuntu w WSL, w katalogu repozytorium. Z PowerShell w katalogu projektu można wejść do tej powłoki poleceniem `wsl -d Ubuntu`. Używaj tego samego użytkownika Ubuntu, który uruchomił instalację. Skrypt wdrożeniowy wybiera katalog konfiguracyjny na podstawie `$HOME`.

## Kontrola po uruchomieniu

```bash
bash deploy.sh ps
curl -fsS http://127.0.0.1:5188/health
ollama list
systemctl --user list-timers starguide-backup.timer
df -h / "$HOME" .
```

Sprawdź, czy kontener `db` ma status `healthy`, kontener `server` działa, a endpoint zwraca `{"database":true}`. Model `bge-m3` powinien być widoczny na liście. Samo działanie endpointu zdrowia nie potwierdza indeksowania.

Poniższe zapytanie sprawdza kolejkę bez wyświetlania treści rozmów.

```bash
bash deploy.sh exec -T db psql -U starguide -d starguide -c \
  "SELECT count(*) AS razem, count(*) FILTER (WHERE embedding IS NULL) AS oczekujace FROM chunk;"
```

Po imporcie liczba oczekujących powinna z czasem maleć. Jeżeli baza jest pusta, oba liczniki mają wartość 0.

## Diagnostyka

| Objaw | Co sprawdzić |
|---|---|
| Panel nie otwiera się w Windows | Sprawdź endpoint najpierw w Ubuntu, potem w PowerShell przez `curl.exe -fsS http://127.0.0.1:5188/health`. Jeżeli działa wyłącznie w Ubuntu, sprawdź przekazywanie portów WSL. |
| Baza działa, serwer zatrzymany | Uruchom `bash deploy.sh logs --tail 60 server`. Sprawdź dostępność plików `keys/master` i `keys/owner` bez drukowania ich zawartości. |
| Panel się otwiera, lecz klient nie ma narzędzi | Sprawdź profil przez `.\starguide.ps1 status starguide-codex` w Windows. Porównaj ścieżkę DLL w konfiguracji z lokalizacją projektu. Przeładuj serwer MCP. |
| Brak rozmowy | Sprawdź aktywność procesu stdio, argument `--project-history`, katalog startowy rozmowy i format źródła. Nie importuj całego katalogu domowego jako obejścia. |
| Wyszukiwanie zwraca tylko dosłowne dopasowania | Sprawdź `ollama list`, kolejkę fragmentów i komunikaty `Indexing delayed` lub `Using lexical search`. Po naprawie indeksator automatycznie ponawia próby. |
| Zatwierdzony sekret nadal niedostępny | Zweryfikuj UUID profilu, `id` żądania, wersję, tryb reguły i termin pięciu minut. Ponowna próba bez `id` tworzy nową prośbę. |
| Zadanie jest nadal oznaczone jako wykonywane | Stan po upływie 30 minut aktualizuje następne wywołanie `tasks_next`. Wywołanie może też zarezerwować kolejne zadanie. |
| Brak miejsca | Sprawdź `df -h`, `docker system df` i `du -sh ~/.local/share/starguide/backups`. Osobno sprawdź dysk hosta Windows. Nie usuwaj wolumenu PostgreSQL. |

Przed udostępnieniem logów usuń tokeny, nazwy prywatnych zasobów i treści użytkownika. Nie dołączaj wyniku `docker compose config` z rozwiniętymi zmiennymi.

## Kopia i próbne odtworzenie

```bash
bash ops/backup.sh
latest=$(ls -t "$HOME"/.local/share/starguide/backups/*.cms | head -1)
test -s "$latest" && bash ops/restore-test.sh "$latest"
journalctl --user -u starguide-backup.service -n 20 --no-pager
```

[Skrypt kopii](../ops/backup.sh) tworzy zrzut PostgreSQL, szyfruje go przez OpenSSL CMS i sprawdza spis zawartości przed nadaniem rozszerzenia `.cms`. [Próba odtworzenia](../ops/restore-test.sh) tworzy tymczasową bazę, odtwarza dane, wypisuje liczbę rekordów w `entry` i `secret`, po czym usuwa bazę próbną. Nie podmienia działającej bazy ani nie sprawdza odszyfrowania każdego sekretu.

| Co zabezpieczyć osobno | Zastosowanie przy odzyskiwaniu |
|---|---|
| `~/.local/share/starguide/backups/*.cms` | Zrzuty danych wraz z regułami, profilami i zaszyfrowanym sejfem. |
| `~/.config/starguide/recovery.key` i `recovery.pub` | Klucz prywatny odszyfrowuje archiwum. Certyfikat publiczny służy do tworzenia kopii. |
| `~/.config/starguide/keys/master` | Odszyfrowanie kluczy danych sejfu. Bez niego sama kopia bazy nie wystarczy do odzyskania wartości. |
| `~/.config/starguide/keys/owner` i `config` | Dostęp właściciela i parametry instalacji, w tym hasło bazy. Przechowuj je w chronionym miejscu. |

Timer użytkownika uruchamia kopię o 02:15 czasu Ubuntu. Sprawdź termin kolejnego wykonania i wynik poprzedniego. Kopie lokalne nie chronią przed utratą komputera. Przechowuj dodatkową kopię poza hostem, a klucze odzyskiwania oddzielnie. Retencja jest ręczna. Brak archiwizacji WAL oznacza możliwość utraty zapisów od ostatniej kopii.

## Aktualizacja

1. Zapisz identyfikator wersji przez `git rev-parse HEAD`. Wykonaj kopię i próbę odtworzenia przed aktualizacją.
2. Sprawdź zmiany w [schemacie](../server/schema.sql). Serwer wykonuje ten plik podczas startu. Powrót do poprzedniego kodu nie cofa zmian bazy.
3. Po pobraniu wybranej wersji wykonaj `bash deploy.sh`. Skrypt odbudowuje panel i kontener serwera. Użyj `bash deploy.sh stop` i `bash deploy.sh start`, jeśli potrzebujesz tylko zatrzymania i wznowienia istniejących kontenerów.
4. Przy zmianach klienta zamknij jego procesy stdio i opublikuj DLL zgodnie z [instrukcją budowy](../README.md). Skrypt `ops/connect.ps1` pozostawia istniejące pliki konfiguracji bez zmian.
5. Powtórz kontrolę usług i testy. Sprawdź, czy profile widzą poprzednie wpisy.

## Testy integracyjne

```bash
bash tests/run.sh
```

Wymagane są działający kontener bazy, lokalny obraz `starguide-server`, model BGE-M3, Python 3, curl i wolny port 5189. Testy tworzą osobną bazę i kontener serwera. Korzystają z zamontowanych kluczy instalacji i generują fikcyjne dane. Pierwsze próby połączenia mogą się nie udać podczas rozruchu. Sprawdź końcowy kod wyjścia 0 i komunikat `Embedding OK`.

Dodatkowe testy Windows wymagają opublikowanej DLL oraz obsługi programów Windows z WSL.

```bash
DOTNET_WIN='/mnt/c/Program Files/dotnet/dotnet.exe' SUITE=companion bash tests/run.sh
```

Test tworzy lokalny profil Windows z prefiksem `smoke-`. Jego token przestaje działać po usunięciu testowej bazy. Aby dołączyć test przeglądarkowy, ustaw `CHROMIUM` na ścieżkę do programu Chromium w Ubuntu oraz `NODE_PATH` na katalog `node_modules` z pakietem `playwright-core`. [Test panelu](../tests/browser.cjs) sprawdza logowanie, zmianę projektu, odczyt skilla i szerokość widoku mobilnego.
