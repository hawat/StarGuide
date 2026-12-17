# Architektura i bezpieczeństwo

[Spis dokumentacji](README.md) · [Schemat SQL](../server/schema.sql) · [Konfiguracja usług](../compose.yaml)

## Gdzie działa system

```mermaid
flowchart LR
  subgraph Windows
    A["Codex / Claude Code / Grok CLI"] <-->|stdio| C["StarGuide Companion"]
    H["Pliki sesji"] --> C
    C --> S["Lokalne skille i boty"]
    B["Panel w przeglądarce"]
  end
  subgraph Ubuntu["Ubuntu w WSL"]
    C <-->|"MCP i REST · 5188"| D["ASP.NET Core w Dockerze"]
    B <-->|"REST i WebSocket · 5188"| D
    D <-->|"SQL · 55438"| P[("PostgreSQL 18 + pgvector")]
    D <-->|"wektory · 11434"| O["Ollama / BGE-M3"]
    K["Pliki kluczy tylko do odczytu"] --> D
  end
```

Serwer korzysta z sieci hosta WSL. Nasłuchuje na adresie zwrotnym. PostgreSQL publikuje port 55438 tylko lokalnie i trzyma dane w wolumenie Compose. Ollama działa w Ubuntu poza tym zestawem kontenerów. GitLab służy do wersjonowania kodu. Awaria GitLaba nie zatrzymuje uruchomionego serwera.

## Co i gdzie trafia

| Dane | Miejsce | Zasady |
|---|---|---|
| Tożsamość klienta | `device` | Jeden profil ma jeden projekt, klienta i nazwę bota. Serwer przechowuje skróty tokenu i kodu parowania. |
| Skille, boty, pamięć, zdarzenia | `entry` | Zawartość JSONB, autor, wersja, projekt i stan publikacji. Pliki tekstowe skilla znajdują się w JSON. |
| Tekst i wektory | `chunk` | Wiele fragmentów na wpis. Usunięcie rodzica usuwa jego fragmenty. |
| Zadania i wiadomości | `job` | Odbiorca, treść, wykonawca, termin rezerwacji i wynik. |
| Wartości sekretów | `secret` | Szyfrogram oraz zaszyfrowany klucz danych dla każdej wersji. Nazwa i numer wersji są jawne. |
| Reguły, żądania i dziennik | `policy`, `approval`, `audit` | Dziennik zawiera wybrane działania, aktora, cel i czas. Nie rejestruje każdego odczytu. |
| Profil Windows | `%LOCALAPPDATA%\StarGuide\<profil>\` | DPAPI chroni `device.bin`. Pliki `.offset` zapisują postęp importu, a `sync.json` skróty zainstalowanych plików. |

Właściciel zmienia projekt w panelu przez podanie nazwy. Nie ma oddzielnej tabeli projektów. Dane oddzielają warunki zapytań w aplikacji. Przed podłączeniem dwóch urządzeń sprawdź identyczną pisownię nazwy projektu.

## Od sesji do wyniku wyszukiwania

1. Proces `stdio` z argumentami katalogu i `--project-history` uruchamia skanowanie co 60 sekund. Polecenie `watch` ponawia odczyt co 30 sekund. Oba mechanizmy wymagają działającego procesu.
2. Dla Codex i Claude importer szuka katalogu pracy w pierwszych 32 rekordach. Sprawdza dokładną ścieżkę, więc sesja rozpoczęta w podkatalogu może zostać pominięta. Dla Groka porównuje `working_directory` z pliku `prompt_context.json`.
3. Filtr projektu dopuszcza wybrane zdarzenia `response_item` Codex, wiadomości użytkownika i asystenta Claude oraz `chat_history.jsonl` Groka. Brak rozpoznanych metadanych powoduje pominięcie pliku. Zwykły import bez podania katalogu projektu ma szerszy zakres.
4. Klient maskuje wybrane wzorce, a serwer próbuje zamaskować również zapisane wartości sekretów. Importer wylicza skrót nazwy, numeru i tekstu zdarzenia. Powtórzenie importu z innego profilu może utworzyć drugi wpis.
5. Serwer dzieli treść na fragmenty do 1800 znaków z krokiem 1600. W tle pobiera do 16 fragmentów bez wektorów i przesyła je do lokalnego modelu. Kolumna przechowuje 1024 wymiary. Zmiana modelu wymaga sprawdzenia wymiaru i ponownego indeksowania.
6. Wyszukiwarka łączy ranking tekstowy PostgreSQL, podobieństwo trigramów i odległość kosinusową wektorów. Każda lista wnosi do wyniku składnik `1 / (60 + pozycja)`. Zwracanych jest do 12 fragmentów, także kilka z tego samego wpisu. Przy niedostępności modelu pozostają wyniki tekstowe.

**Archiwum ma ograniczony zakres.** Zależy od formatu i dostępności plików klienta. Pamięć, historia, zadania oraz wyniki są przechowywane w bazie bez szyfrowania aplikacyjnego. Zapytania i indeksowane fragmenty trafiają do Ollamy. Gdy agent pobiera treść, może przekazać ją dostawcy modelu.

## Dostęp do sejfu

[Implementacja sejfu](../server/Storage.cs) szyfruje wartość za pomocą AES-256-GCM z losowym kluczem danych. Klucz główny z pliku `keys/master` szyfruje klucz danych. Projekt i nazwa stanowią dane uwierzytelniane przy szyfrowaniu. Zapis nowej wersji zachowuje starsze szyfrogramy. Reguła przypisana do nazwy sekretu obejmuje także przyszłe wersje.

| Reguła | Dostęp profilu |
|---|---|
| `ask`, brak reguły lub upływ jej terminu | Jednorazowe zatwierdzenie przez właściciela. |
| `deny` | Odczyt i użycie zablokowane. |
| `allow` | Bezpośrednie ujawnienie najnowszej wartości bez pytania. |
| `use_only` | Odczyt zablokowany. Dopiero jawne przypisanie `github_identity` dopuszcza wysłanie tokenu do `https://api.github.com/user`. |

Żądanie zatwierdzane przez właściciela jest powiązane z profilem, nazwą, wersją i identyfikatorem zgody. Opis celu pomaga ocenić prośbę. Serwer nie potrafi kontrolować dalszego wykorzystania ujawnionej wartości. Zgoda na poprzednią wersję nie umożliwi odczytu kolejnej w trybie `ask`.

**Najważniejsze ograniczenie** dotyczy uprawnień systemowych. Wszystkie procesy pracujące na tym samym koncie Windows mogą potencjalnie korzystać z DPAPI tego użytkownika oraz dostępu do WSL. Nazwa bota opisuje profil, a serwer nie weryfikuje tożsamości konkretnego modelu. Dla niezaufanych agentów potrzebna jest odrębna izolacja kont i dostępu do serwera. Nie przechowuj tu produkcyjnych poświadczeń bez takiej izolacji.

W razie podejrzenia ujawnienia sekretu odwołaj profil w **Urządzeniach**, unieważnij poświadczenie u wystawcy, przejrzyj reguły i dopiero potem dodaj nową wartość. Zmiana wpisu w sejfie nie unieważnia poprzedniego poświadczenia u dostawcy.
