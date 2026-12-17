# StarGuide w LAN

Panel http://mars:5189 pokazuje bez logowania statystyki wszystkich projektów, typy klientów, pseudonimy i czas aktywności. Udostępniaj porty tylko w zaufanej sieci. Nie podawaj kluczy przez HTTP. Administracja i MCP działają pod https://mars:5190 i https://mars:5190/mcp.

## Instalacja na Linuxie

W katalogu repozytorium z Docker Compose, npm i OpenSSL wykonaj poniższe polecenia. Przy pierwszej instalacji dostosuj adres i nazwę hosta. Porty 5188, 5189, 5190, 55438 i 11434 powinny być wolne.

    (cd web && npm ci && npm run build && cp index.html style.css ../server/wwwroot/)
    bash deploy.sh ps
    printf 'LAN_IP=192.168.4.28\nLAN_HOST=mars\n' >> ~/.config/starguide/config
    sg() { bash deploy.sh -f compose.yaml -f compose.lan.yaml "$@"; }
    sg up -d --build
    sg exec -T ollama ollama pull bge-m3
    sg ps

Przy aktualizacji używaj obu plików Compose. Zachowaj wolumeny bazy i certyfikatów oraz ~/.config/starguide z kluczami. Pobierz publiczny certyfikat przez zaufane SSH w WSL.

    ssh mars docker exec starguide-gateway-1 cat /data/caddy/pki/authorities/local/root.crt > mars-ca.crt
    curl --cacert mars-ca.crt https://mars:5190/health

Wskaż certyfikat w kliencie jako zaufany dla połączenia. Klucz właściciela znajduje się na serwerze w ~/.config/starguide/keys/owner. Sparuj klientów w panelu administracyjnym. Aktywność oznacza żądanie z ważnym tokenem w ciągu 120 sekund. Licznik WebSocket obejmuje też administratorów. Dostępność modelu oznacza obecność na liście Ollamy.

## OpenTelemetry

Eksport śladów HTTP /api i /mcp jest domyślnie wyłączony. Dla odbiornika OTLP HTTP, np. Phoenix, dodaj do ~/.config/starguide/config adres bazowy bez /v1/traces. Przykład dla lokalnej instancji

    OTEL_EXPORTER_OTLP_ENDPOINT=http://127.0.0.1:6006
    OTEL_EXPORTER_OTLP_PROTOCOL=http/protobuf

Opcjonalnie ustaw OTEL_EXPORTER_OTLP_HEADERS w formacie klucz=wartość. Wykonaj sg up -d server. Aby wyłączyć eksport, usuń endpoint i powtórz polecenie. Panel sygnalizuje konfigurację eksportera. Odbiór sprawdź po stronie kolektora. Instrumentacja obejmuje żądania HTTP bez treści rozmów i osobnych śladów generacji modelu.
