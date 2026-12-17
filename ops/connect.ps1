# Register Windows project profiles without changing global MCP settings.
$ErrorActionPreference = 'Stop'
$root = Split-Path $PSScriptRoot
$dll = Join-Path $root '.local/client/starguide.dll'
if (-not (Test-Path -LiteralPath $dll)) { throw 'Publish companion before connecting.' }
$owner = wsl.exe -d Ubuntu -- bash -lc 'cat ~/.config/starguide/keys/owner'
if ($LASTEXITCODE -ne 0 -or $owner -notmatch '^[a-f0-9]{64}$') { throw 'Missing owner key' }
$cmd = (Get-Command dotnet.exe).Source
foreach ($client in 'claude','codex','grok') {
    $profile = "starguide-$client"
    $cfg = switch ($client) {
        'claude' { '.mcp.json' }
        'codex' { '.codex/config.toml' }
        'grok' { '.grok/config.toml' }
    }
    $target = Join-Path $root $cfg
    if (Test-Path -LiteralPath $target) { Write-Warning "Keeping $cfg"; continue }
    if (-not (Test-Path -LiteralPath "$env:LOCALAPPDATA/StarGuide/$profile/device.bin")) {
        $body = @{project='StarGuide';client=$client;bot='default';name="$env:COMPUTERNAME-$client"} | ConvertTo-Json
        $result = Invoke-RestMethod -Uri 'http://127.0.0.1:5188/api/v1/devices_pair' -Method Post -Headers @{Authorization="Bearer $owner"} -ContentType 'application/json' -Body $body
        $result.code | & $cmd $dll pair $profile
        if ($LASTEXITCODE -ne 0) { throw 'Pairing failed' }
    }
    & $cmd $dll status $profile | Out-Null
    if ($LASTEXITCODE -ne 0) { throw 'Device unavailable' }
    $params = @($dll,'stdio',$profile,$root,'--project-history')
    if ($client -eq 'claude') {
        $content = @{mcpServers=@{starguide=@{command=$cmd;args=$params}}} | ConvertTo-Json -Depth 6
    } else {
        $content = "[mcp_servers.starguide]`ncommand = $(ConvertTo-Json $cmd -Compress)`nargs = $(ConvertTo-Json -InputObject $params -Compress)`nenabled = true`n"
    }
    [void][IO.Directory]::CreateDirectory((Split-Path $target))
    [IO.File]::WriteAllText($target,$content,[Text.UTF8Encoding]::new($false))
    Write-Host "Configured $cfg"
}
