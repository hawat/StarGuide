$ErrorActionPreference = 'Stop'
$dll = Join-Path $PSScriptRoot '.local/client/starguide.dll'
if ($args[0] -eq 'panel') {
    $key = wsl.exe -d Ubuntu -- bash -lc 'cat ~/.config/starguide/keys/owner'
    if ($LASTEXITCODE -ne 0 -or $key -notmatch '^[0-9a-f]{64}$') { throw 'Owner key unavailable' }
    Set-Clipboard -Value $key
    Start-Process 'http://127.0.0.1:5188/'
    Write-Host 'Klucz administratora w schowku. Wklej go w panelu. Schowek zostanie wyczyszczony za 45 sekund.'
    Start-Sleep -Seconds 45
    if ((Get-Clipboard) -eq $key) { Set-Clipboard -Value '' }
    return
}
if (-not (Test-Path -LiteralPath $dll)) { throw 'Publish companion to .local/client first.' }
& dotnet $dll @args
exit $LASTEXITCODE
