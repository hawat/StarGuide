# Dokumentacja StarGuide

StarGuide łączy sesje Codex, Claude Code i Grok przez wspólny serwer w Ubuntu w WSL. Każdy profil klienta należy do jednego projektu. Zacznij od scenariusza właściwego dla swojej roli.

| Chcę… | Gdzie zacząć |
|---|---|
| Otworzyć panel, zbudować system lub dodać drugi komputer | [Instalacja i pierwsze uruchomienie](../README.md) |
| Przekazać pracę z Codex do Groka albo Claude | [Przewodnik użytkownika](praca-z-agentami.md) |
| Poznać przepływ danych i granice dostępu | [Architektura i bezpieczeństwo](architektura.md) |
| Zintegrować klienta z serwerem | [API, narzędzia i zasoby MCP](api.md) |
| Sprawdzić awarię, kopię zapasową lub aktualizację | [Instrukcja administratora](administracja.md) |

Dokumentacja opisuje implementację z commitu `a518177`. Lokalna konfiguracja klienta, dane PostgreSQL, klucze i kopie zapasowe pozostają poza Git. Sklonowanie kodu nie przenosi działającej instalacji.

**Przed podłączeniem projektu** sprawdź, które profile mają widzieć rozmowy. Skrypt `ops/connect.ps1` włącza import również starszych, pasujących sesji. Każdy profil projektu może wyszukiwać wspólną pamięć i archiwum.
