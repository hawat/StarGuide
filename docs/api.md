# API i MCP

[Spis dokumentacji](README.md) · [Implementacja operacji](../server/Actions.cs) · [Sygnatury MCP](../server/Tools.cs) · [Testy integracyjne](../tests/api.py)

## Połączenie

Domyślny adres w WSL i na lokalnym Windows to `http://127.0.0.1:5188`. Operacje REST przyjmują JSON. Dla chronionych tras wyślij nagłówek `Authorization: Bearer <token>`. Nie przekazuj klucza właściciela modelowi. W przeglądarce serwer wymaga zgodności nagłówka Origin ze schematem i hostem żądania, jeżeli nagłówek występuje.

| Trasa | Dostęp i działanie |
|---|---|
| `GET /health` | Publiczna. Odpowiedź `{"database":true}` potwierdza zapytanie do PostgreSQL. |
| `POST /api/v1/pair` | Bez tokenu. JSON z polem `code` wymienia kod jednorazowy na `token` i obiekt `device`. |
| `POST /api/v1/{operation}` | Profil klienta lub właściciel. Wstaw nazwę operacji z poniższych tabel. Dla wywołania bez parametrów wyślij `{}`. |
| `/mcp` | MCP Streamable HTTP, tryb bezstanowy, tylko token profilu. Lokalny klient przekłada stdio na żądania HTTP. |
| `GET /events` | WebSocket po uwierzytelnieniu. Komunikat `refresh` sugeruje ponowne pobranie danych. Nie zawiera wyniku zadania. |
| `GET /openapi/v1.json` | Uwierzytelniony opis tras. Wspólna trasa operacji przyjmuje dowolny obiekt JSON, więc pola opisano poniżej. |

Właściciel przekazuje w każdym wywołaniu operacji REST pole `project`, np. `"StarGuide"`. Serwer pobiera projekt klienta z przypisanego profilu i ignoruje jego pole `project`. Nazwa projektu rozróżnia wielkość liter. Oznaczenie `?` poniżej wskazuje pole opcjonalne. Identyfikatory są ciągami UUID.

## Narzędzia MCP dostępne także przez REST

| Operacja | Parametry | Wynik lub skutek |
|---|---|---|
| `agents_list` | brak | Profile z identyfikatorem, klientem, botem i ostatnią aktywnością. |
| `skills_search` | `query?` | Wersje skilli dopasowane po fragmencie nazwy. |
| `skills_get` | `name, version?` | Jedna wersja, domyślnie najnowsza według daty utworzenia. |
| `skills_publish` | `name, version, body` | Propozycja skilla. Pole `body.instructions` jest wymagane. |
| `bots_list` | `query?` | Wersje botów pasujące do nazwy. |
| `bots_get` | `name, version?` | Jedna definicja bota. |
| `bots_publish` | `name, version, body` | Propozycja bota z `body.instructions`. |
| `memory_store` | `name, body` | Nowy wpis, zwykle z `body.text` i `body.source`. |
| `memory_update` | `id, name, body` | Nowy wpis z odwołaniem do poprzedniego. |
| `memory_search` | `query` | Fragmenty pamięci. |
| `sessions_search` | `query` | Fragmenty archiwum. |
| `sessions_read` | `id` | Jedno zdarzenie według UUID wpisu. |
| `sessions_history` | `name, offset?` | Do 50 zdarzeń o podanej nazwie. Przesunięcie jest liczbą całkowitą od 0. |
| `context_get` | `query?` | Wspólne wyniki z czterech rodzajów wpisów. |
| `messages_send` | `recipient, text` | Wiadomość do klienta lub UUID profilu. |
| `messages_read` | brak | Do 100 najnowszych widocznych wiadomości, w tym wysłane. |
| `tasks_submit` | `recipient, text` | Identyfikator i status zadania. |
| `tasks_next` | brak | Atomowa rezerwacja najstarszego dostępnego zadania. Tylko profil. |
| `tasks_status` | `id?` | Jedno widoczne zadanie albo do 100 najnowszych. |
| `tasks_complete` | `id, text, status?` | Wynik od wykonawcy. Tylko dokładna wartość `failed` oznacza błąd, pozostałe dają `completed`. |
| `secrets_list` | brak | Nazwy i najnowsze numery wersji w projekcie. |
| `secrets_request` | `name, purpose, id?` | Tylko profil. Prośba, stan wcześniejszego żądania lub obiekt z polem `value`. |
| `secrets_use` | `name, operation` | Tylko profil. Wspierana operacja `github_identity` zwraca login albo kod odpowiedzi GitHub. |

Dla skilli i botów nazwa ma 1–63 znaki, zaczyna się małą literą ASCII lub cyfrą, dalej dopuszcza też myślnik. Wersja składa się z trzech grup cyfr oddzielonych kropkami. Publikacja tej samej wersji pod tą samą nazwą w tym samym projekcie i rodzaju wpisu jest odrzucana.

### Przykład wywołania MCP

Po inicjalizacji sesji MCP i pobraniu `tools/list` klient może wysłać taką wiadomość JSON-RPC.

```json
{
  "jsonrpc": "2.0",
  "id": 7,
  "method": "tools/call",
  "params": {
    "name": "memory_store",
    "arguments": {
      "name": "Decyzja SG-01",
      "body": {"text": "Wyszukiwanie tekstowe działa także po wyłączeniu Ollamy."}
    }
  }
}
```

Ten sam zapis przez REST wymaga wysłania zawartości `arguments` jako ciała `POST /api/v1/memory_store`. Zwrócona tablica zawiera obiekt z `id`. Przy odpowiedzi MCP sprawdź także `result.isError` i dane w `result.content`.

### Zasoby MCP

Metoda `resources/read` pobiera JSON według szablonu URI. Zastąp parametry w nawiasach klamrowych wartościami właściwymi dla projektu.

- `starguide://skills/{name}/{version}`
- `starguide://bots/{name}`
- `starguide://sessions/{id}`
- `starguide://memory/{id}`
- `starguide://tasks/{id}`

## Operacje dostępne wyłącznie przez REST

Pola w tabeli są dodatkiem do pola `project` wymaganego dla właściciela.

| Operacja | Parametry | Dostęp i skutek |
|---|---|---|
| `sessions_import` | `name, version, body` | Profil lub właściciel. Identyfikator wersji uczestniczy w deduplikacji w obrębie autora i nazwy. Dla porządku zdarzeń podaj `body.number`. |
| `sessions_list`, `memory_list` | `query?, offset?` | Profil lub właściciel. Strony po 200 rekordów. Podobnie działają REST `skills_search` i `bots_list`. |
| `memory_get` | `id` | Profil lub właściciel. Pełny wpis. |
| `overview` | brak | Właściciel. Liczniki według rodzaju wpisu i liczba oczekujących publikacji. |
| `devices_pair` | `name, client, bot` | Właściciel. Tworzy kod ważny przez 10 minut. |
| `devices_revoke` | `id` | Właściciel. Wyłącza profil oraz unieważnia token i kod. |
| `entry_approve`, `entry_delete` | `id` | Właściciel. Publikacja albo trwałe usunięcie wpisu i jego fragmentów z bazy. |
| `secrets_put` | `name, value` | Właściciel. Tworzy kolejną wersję. Pusta tablica oznacza normalną odpowiedź. |
| `policies_list` | brak | Właściciel. Reguły urządzeń projektu. |
| `policies_set` | `device, name, mode, until?, allowed_operation?` | Właściciel. UUID profilu, nazwa sekretu, tryb i opcjonalny termin ISO 8601 ze strefą. Dla `use_only` podaj `github_identity` w `allowed_operation`. |
| `approvals_list` | brak | Właściciel. Aktywne prośby oczekujące na decyzję. |
| `approvals_decide` | `id, allow` | Właściciel. Tylko logiczne `true` udziela zgody. |
| `tasks_resolve` | `id, status` | Właściciel. `pending` ponawia zadanie, inne wartości anulują je. |
| `audit_list` | brak | Właściciel. Ostatnie 100 zapisów ze wszystkich projektów, niezależnie od pola `project`. |

## Interpretacja odpowiedzi

- **200 z pustą tablicą** może oznaczać brak danych, pominięty duplikat importu albo niespełniony warunek zmiany. Przy `tasks_complete` potwierdź obecność zwróconego identyfikatora i stanu. Przy decyzjach sprawdź identyfikator żądania.
- **400** oznacza między innymi brak wymaganego pola albo duplikat wersji. **409** oznacza konflikt unikalności obsłużony przez bazę.
- **401** wskazuje na brak ważnego uwierzytelnienia lub wykorzystany kod parowania. **403** może wynikać z reguły dostępu, nagłówka Origin albo użycia klucza właściciela do MCP.
- Po **500** lub zerwaniu połączenia sprawdź stan przed ponownym zapisem. Utworzenie zadania, wpisu pamięci lub wersji sekretu może powtórzyć wcześniejszy skutek.
