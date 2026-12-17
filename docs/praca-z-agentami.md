# Praca z agentami

[Spis dokumentacji](README.md) · [Parametry narzędzi](api.md)

## Pierwsze przekazanie zadania

Otwórz ten sam katalog projektu w dwóch klientach. Poniższy przykład zakłada profile `starguide-codex` i `starguide-grok`. Jeżeli używasz Claude, zastąp odbiorcę `grok` nazwą `claude`.

1. W PowerShell w katalogu repozytorium wykonaj `.\starguide.ps1 status starguide-codex`. Na liście powinny wystąpić oba profile. Pole `active` oznacza kontakt z API w ciągu ostatnich dwóch minut. Klient może być połączony, choć agent aktualnie nie przetwarza poleceń.
2. Przekaż Codexowi poniższe polecenie.

   > Użyj StarGuide. Zapisz przez memory_store wpis „Decyzja SG-01” z polem body.text „Wyszukiwanie tekstowe ma działać przy wyłączonej Ollamie”. Przez tasks_submit wyślij do grok zadanie „Zaproponuj test decyzji SG-01”. Podaj mi identyfikator zadania.

3. W Groku poproś o odczyt kolejki.

   > Wyświetl tasks_status. Jeśli na początku kolejki jest zadanie SG-01, pobierz je przez tasks_next. Sprawdź treść decyzji przez memory_search. Zapisz propozycję testu przez tasks_complete z identyfikatorem pobranego zadania. Nie wyłączaj usług.

4. W panelu wybierz **Zadania**. Znajdź identyfikator otrzymany w kroku 2. Oczekiwany wynik to `completed` oraz odpowiedź w polu `result`. Codex może pobrać tę samą odpowiedź przez `tasks_status` z parametrem `id`.

**Wybór odbiorcy.** Nazwa klienta pozwala odebrać zadanie dowolnemu profilowi tego klienta w projekcie. Aby wskazać konkretny komputer i bota, użyj UUID z zakładki **Urządzenia**. Narzędzie `tasks_next` pobiera najstarsze pasujące zadanie i od razu je rezerwuje. Do samego przeglądania używaj `tasks_status`.

| Stan | Co zrobić |
|---|---|
| `pending` | Poproś odbiorcę o wywołanie `tasks_next`. Serwer sam nie uruchamia aplikacji. |
| `running` | Odbiorca ma 30 minut na odesłanie wyniku. Nie ma funkcji przedłużania rezerwacji. |
| `waiting_for_user` | Rezerwacja wygasła i kolejne wywołanie `tasks_next` wykryło przekroczenie czasu. Sprawdź, co już wykonano. |
| `completed` lub `failed` | Przeczytaj wynik. W razie potrzeby utwórz nowe zadanie. |
| `cancelled` | Serwer odrzuci spóźniony wynik. Anulowanie wpisu nie zatrzymuje procesu w aplikacji odbiorcy. |

Ponowienie z panelu zwalnia wcześniejszą rezerwację. Przed ponowieniem potwierdź, że poprzedni wykonawca zakończył pracę. Do wymiany uwag bez rezerwacji używaj `messages_send` i `messages_read`.

## Wybór źródła wiedzy

| Potrzeba | Narzędzie | Jak interpretować wynik |
|---|---|---|
| Uzgodniona decyzja | `memory_search` | Sprawdź datę i źródło. Poprzednie wersje pozostają w wynikach. |
| Oryginalna wypowiedź | `sessions_search`, potem `sessions_read` | Przekaż UUID zdarzenia z wyniku wyszukiwania. |
| Ciąg rozmowy | `sessions_history` | Użyj dokładnego pola `name`. Kolejne strony mają przesunięcia 0, 50, 100. |
| Start nowej sesji | `context_get` | Otrzymasz do 12 fragmentów pamięci, rozmów, skilli i botów. |

Wpis pamięci warto opatrzyć polem `body.source` z identyfikatorem rozmowy albo commitu. Przy zmianie decyzji użyj `memory_update` z UUID poprzedniego wpisu. Serwer zapisze powiązanie w `body.previous`. Kontekst zawiera wypowiedzi innych agentów. Sprawdź ich pochodzenie przed użyciem poleceń lub kodu.

## Publikacja skilla i bota

W panelu wybierz **Skille**, nazwę `decision-review` i wersję `1.0.0`. W polu JSON umieść samą treść pakietu.

```json
{
  "description": "Przegląd decyzji architektonicznej",
  "instructions": "Odszukaj decyzję, wskaż jej źródło i zaproponuj test.",
  "files": {"references/checklist.md": "Sprawdź datę, autora i skutki decyzji."}
}
```

W zakładce **Boty** utwórz `reviewer` w wersji `1.0.0`.

```json
{
  "description": "Recenzent projektu",
  "instructions": "Pobierz skill decision-review przez skills_get i zastosuj go do wskazanej decyzji. Nie zmieniaj plików."
}
```

Publikacja w panelu jest od razu dostępna. Propozycja wysłana przez agenta wymaga użycia **Pokaż treść** i **Zatwierdź wersję**. Przejrzyj również pliki pomocnicze. Aby lokalnie zainstalować zatwierdzone pakiety w bieżącym katalogu, uruchom `.\starguide.ps1 sync starguide-codex $PWD.Path`.

| Klient | Katalog skilli | Definicje botów |
|---|---|---|
| Codex | `.agents/skills/` | `.codex/agents/*.toml` |
| Claude Code | `.claude/skills/` | `.claude/agents/*.md` |
| Grok CLI | `.grok/skills/` | `.grok/agents/*.md` |
| Grok z opcją `--desktop` | `.cursor/skills/` | `.cursor/agents/*.md` |

Synchronizacja pomija cały pakiet z polami `requires`, `tools`, `secrets` lub `memory`. Obsługuje tekstowe pliki skilla bezpośrednio w `scripts/`, `templates/` lub `references/`. Przy komunikacie `Conflict` porównaj lokalny plik z wersją serwerową. Zapisz własne zmiany w osobnym miejscu przed ręcznym rozstrzygnięciem konfliktu. Synchronizacja nie usuwa starych plików ani nie publikuje zmian zwrotnych.

## Zgoda na ujawnienie sekretu

Do próby użyj fikcyjnej wartości. W **Sejfie** dodaj nazwę `demo/test`. Poproś klienta o `secrets_request` z celem „test zgody”. W zakładce **Zgody** sprawdź urządzenie, bota, cel i wersję. Wybierz **Odmów**, aby sprawdzić przepływ bez ujawniania wartości.

Po wybraniu **Zezwól raz** ten sam profil musi ponowić żądanie z otrzymanym `id`, nazwą i celem. Zgoda wygasa pięć minut od utworzenia żądania. Pominięcie identyfikatora tworzy kolejną prośbę. Szczegóły reguł i ograniczeń opisuje [architektura](architektura.md).
