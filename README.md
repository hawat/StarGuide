# StarGuide

**Polski** · [English](README.en.md)

**StarGuide to prywatny serwer, dzięki któremu agenci AI mogą korzystać ze wspólnej pamięci projektu i przekazywać sobie zadania.** Uruchamiasz go na własnym komputerze lub w sieci lokalnej. Po zmianie narzędzia lub urządzenia możesz wrócić do zapisanych ustaleń bez przeklejania całej rozmowy.

## Dla kogo jest StarGuide?

StarGuide przyda Ci się, jeśli pracujesz nad kilkoma projektami, korzystasz z narzędzi takich jak Codex, Claude czy Grok albo kontynuujesz pracę na różnych komputerach. Jedną instalacją zarządza **jeden właściciel**. Każdy profil klienta przypisujesz do konkretnego projektu i decydujesz o jego dostępie do sekretów.

## Co możesz zrobić?

- **Odtworzyć kontekst pracy.** Zapisuj decyzje w pamięci projektu, importuj historię rozmów i wyszukuj wcześniejsze ustalenia po słowach lub znaczeniu.
- **Przekazać zadanie innemu agentowi.** Wyślij wiadomość lub zlecenie, sprawdź jego stan i odbierz wynik w narzędziu, w którym zaczęła się praca.
- **Współdzielić instrukcje.** Publikuj kolejne wersje umiejętności (skilli) i konfiguracji botów, a następnie synchronizuj je z wybranymi klientami.
- **Kontrolować dostęp.** W panelu WWW sprawdzisz ostatnią aktywność urządzeń, cofniesz dostęp klientowi i rozpatrzysz prośby o odczyt sekretów z zaszyfrowanego sejfu.

Przykładowo, w Codexie zapisujesz decyzję, że wyszukiwanie ma działać także bez Ollamy. Zlecasz Grokowi przygotowanie testu. Gdy poprosisz Groka o sprawdzenie kolejki, może odczytać decyzję i zapisać propozycję testu. Wynik znajdziesz w Codexie lub w zakładce **Zadania**. [Przejdź przez ten przykład krok po kroku](docs/praca-z-agentami.md#pierwsze-przekazanie-zadania).

## Od czego zacząć?

Jeśli chcesz udostępnić serwer kilku urządzeniom, skorzystaj z [instrukcji instalacji w sieci lokalnej](docs/lan.md). Poniższe polecenia dotyczą lokalnej instalacji w Windows z Ubuntu w WSL.

**[Dokumentacja StarGuide](docs/README.md)** · [Praca z agentami](docs/praca-z-agentami.md) · [API i MCP](docs/api.md) · [Architektura i bezpieczeństwo](docs/architektura.md) · [Administracja](docs/administracja.md)

## Pierwsze użycie na tym komputerze

W PowerShell w katalogu repozytorium wykonaj

```powershell
.\starguide.ps1 panel
```

Skrypt otworzy http://127.0.0.1:5188/ i skopiuje klucz administratora do schowka na 45 sekund. Wklej go w formularzu. Historia schowka i synchronizacja schowka mogą zachować kopię. Alternatywnie otwórz panel ręcznie i pobierz klucz w prywatnym terminalu Ubuntu z pliku `~/.config/starguide/keys/owner`. Nie przesyłaj klucza agentom ani w rozmowach.

W projekcie StarGuide uruchom ponownie klienta lub przeładuj jego serwery MCP. Jeżeli klient pyta o zaufanie do konfiguracji projektu, sprawdź polecenie i ścieżkę DLL. Pliki konfiguracyjne są lokalne i pominięte w Git. Claude Code korzysta z .mcp.json, Grok CLI z .grok/config.toml, Codex z .codex/config.toml. Aplikacje desktopowe mogą wymagać ręcznego dodania tego samego polecenia stdio.

Przykład polecenia dla agenta w Codex

> Użyj StarGuide memory_store, zapisz wpis o nazwie „Architektura” i treści „Do indeksowania używamy BGE-M3”. Następnie zleć przez tasks_submit klientowi grok sprawdzenie decyzji.

W Groku

> Pobierz zadanie przez tasks_next. Wyszukaj kontekst przez context_get, przygotuj ocenę i przekaż wynik przez tasks_complete.

Wynik znajdziesz w zakładce Zadania. Zlecenie czeka, aż agent wywoła narzędzie odbioru. Rezerwacja trwa 30 minut. Po upływie tego czasu kolejne pobranie przenosi zadanie do weryfikacji. Przed ponowieniem sprawdź skutki poprzedniego wykonania.

## Skille, boty i rozmowy

Skille i boty mają nazwy z małych liter ASCII, cyfr i myślników oraz wersje x.y.z. W panelu wprowadź treść JSON, np.

```json
{
  "description": "Przegląd decyzji projektu",
  "instructions": "Znajdź w pamięci źródła decyzji i opisz jej następstwa.",
  "files": {"references/checklist.md":"Sprawdź założenia i datę."}
}
```

Dla botów używaj description i instructions. Wersje agentów wymagają zatwierdzenia w panelu po obejrzeniu treści. Publikacja administratora jest od razu aktywna. Sprawdź dołączone skrypty przed zatwierdzeniem. Synchronizacja pobiera ostatnio opublikowaną według daty utworzenia spośród zaakceptowanych wersji. Pomija deklaracje ograniczeń, których adapter nie potrafi egzekwować. Konflikt lokalny zatrzymuje instalację danego pakietu. Usunięcia w bazie nie kasują plików lokalnych.

```powershell
.\starguide.ps1 status starguide-codex
.\starguide.ps1 sync starguide-codex $PWD.Path
.\starguide.ps1 sync starguide-claude $PWD.Path
.\starguide.ps1 sync starguide-grok $PWD.Path
.\starguide.ps1 sync starguide-grok $PWD.Path --desktop
```

Lokalne konfiguracje z ops/connect.ps1 włączają import w tle podczas pracy procesu stdio. Zbierane są również starsze pasujące zdarzenia. Importer porównuje katalog projektu z metadanymi plików JSONL lub Zstandard w katalogach klienta. Grok wymaga chat_history.jsonl i prompt_context.json. Brak lub inny format metadanych powoduje pominięcie sesji. Aby wyłączyć import, usuń dwa ostatnie argumenty polecenia stdio (katalog oraz --project-history) i przeładuj klienta. Ręczne wczytanie wyłącznie wskazanego pliku lub katalogu, także eksportów Markdown, działa bez filtra projektu. Zwróć uwagę, że cały katalog docelowy trafi do projektu profilu.

```powershell
.\starguide.ps1 import starguide-grok C:\Eksport\rozmowa.md
.\starguide.ps1 watch starguide-claude C:\Eksport\StarGuide
```

Przy braku połączenia importer ponawia odczyt z zachowanych plików źródłowych po wznowieniu. Nie usuwa oryginałów. Maskowanie wzorców i znanych sekretów nie chroni przed wszystkimi wariantami danych wrażliwych. Archiwum jest dostępne wszystkim profilom danego projektu. Narzędzia sessions_search i sessions_history zwracają fragmenty oraz uporządkowane zdarzenia. Usunięcie wpisu w panelu usuwa także jego wektory, lecz nie lokalną historię ani kopie zapasowe.

## Sejf

Dodaj wartość w panelu Sejf. Nowa wartość pod tą samą nazwą tworzy wersję. Domyślna reguła ask wymaga utworzenia żądania secrets_request z name i purpose, zgody w panelu i powtórzenia wywołania z tym samym name i id żądania. Zgoda jest jednorazowa i wygasa po 5 minutach. Reguła dotyczy UUID profilu urządzenia i nazwy sekretu w jego projekcie. allow pozwala ujawnić wartość, deny blokuje, use_only z jawnie wybranym github_identity pozwala jedynie sprawdzić login przez api.github.com/user. Nie używaj tego ostatniego trybu dla innych poświadczeń.

**Granica zaufania obejmuje konto Windows i WSL.** Proces z uprawnieniami użytkownika może odczytać pliki WSL lub korzystać z DPAPI tego użytkownika. Profile oddzielają dostęp w API, ale nie izolują wrogiego procesu działającego na tym samym koncie. Klient używa trwałego tokenu do odwołania w panelu. Jeśli agent widzi wartość sekretu, może ona trafić do operatora modelu. Nie powierzaj temu prototypowi produkcyjnych sekretów bez izolacji systemowej i przeglądu bezpieczeństwa.

## Dodatkowy komputer

Serwer i baza nasłuchują tylko na adresie zwrotnym. Z drugiego komputera Windows z dostępem SSH do Ubuntu, np. przez prywatny VPN, uruchom tunel i pozostaw aktywny.

```powershell
ssh -N -L 127.0.0.1:5188:127.0.0.1:5188 użytkownik@adres-ubuntu
```

Przenieś folder .local/client oraz skrypt starguide.ps1 lub zbuduj klienta lokalnie. W panelu Urządzenia utwórz kod z nazwą klienta codex, claude lub grok i nazwą bota. Kod działa raz przez 10 minut. Podaj go interaktywnie.

```powershell
.\starguide.ps1 pair laptop-codex
.\starguide.ps1 status laptop-codex
.\starguide.ps1 setup laptop-codex
```

setup dodaje wpis użytkownika przez CLI dostawcy i robi lokalną kopię istniejącej konfiguracji. Wpis użytkownika udostępnia dany projekt we wszystkich sesjach tego klienta. Dla izolacji stosuj osobne profile i konfiguracje projektowe. Nie udostępniaj portu bazy innym komputerom.

## Budowa i utrzymanie

Potrzebne są WSL Ubuntu z Docker Compose, Node.js, npm i Ollama oraz Windows z .NET SDK 10. W PowerShell:

```powershell
wsl -d Ubuntu -- ollama pull bge-m3
wsl -d Ubuntu -- bash deploy.sh
dotnet publish companion -r win-x64 --self-contained true -o .local/client
.\ops\connect.ps1
wsl -d Ubuntu -- bash deploy.sh ps
wsl -d Ubuntu -- bash deploy.sh logs --tail 40 server
wsl -d Ubuntu -- bash tests/run.sh
```

Na tym komputerze SDK 10 użyte do publikacji jest w katalogu tymczasowym sg-sdk. Do uruchamiania gotowej DLL wystarcza systemowe dotnet. Serwer stosuje schemat przy starcie. Narzędzia są dostępne przez POST /api/v1/{operation} z JSON oraz nagłówkiem Authorization Bearer, dokument OpenAPI pod /openapi/v1.json, MCP pod /mcp, powiadomienia pod /events. Panel wymaga pola project. Profil klienta zawsze używa projektu z bazy. W razie niedostępności Ollama działa wyszukiwanie tekstowe.

Testy tworzą tymczasową bazę i kontener na porcie 5189. Dodatkowo ustaw SUITE=companion w Ubuntu do testów Windows, a CHROMIUM i NODE_PATH z playwright-core do testu panelu. WSL i Docker muszą działać, aby serwer był dostępny. Restart usług po uruchomieniu Dockera zapewnia polityka unless-stopped.

## Kopie zapasowe

W Ubuntu wykonaj `bash ops/timer.sh` do instalacji timera użytkownika. Codziennie o 02:15 czasu WSL uruchamia się pg_dump z szyfrowaniem CMS. Weryfikacja ostatniej kopii w odrębnej bazie:

```bash
bash ops/backup.sh
bash ops/restore-test.sh "$(ls -t ~/.local/share/starguide/backups/*.cms | head -1)"
systemctl --user status starguide-backup.timer
```

Archiwa przechowuj również poza tym komputerem. Oddzielnie zabezpiecz ~/.config/starguide/recovery.key oraz ~/.config/starguide/keys/master. Pierwszy odszyfrowuje kopię bazy, drugi jest potrzebny do otwarcia sejfu. Klucz owner umożliwia zarządzanie serwerem. Timer działa w sesji systemd użytkownika Ubuntu i nadrabia opuszczone wykonanie po uruchomieniu. Brak automatycznej rotacji kopii i archiwizacji WAL. Monitoruj zajętość dysku.
[Serwer LAN, panel stanu i OpenTelemetry](docs/lan.md)
