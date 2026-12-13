# Gate cross-elevation S4.6 — roda no PC do usuario.
# Pre-condicao: build Release do Helper feito (dotnet build ResetExplode.Helper -c Release).
# O script pede UAC para o servidor (Helper elevado); o cliente roda sem elevacao.
# Resultado em s46-log.txt, na mesma pasta. Nenhuma operacao privilegiada: so Ping.
$ErrorActionPreference = 'Continue'
$helper = Join-Path $PSScriptRoot '..\ResetExplode.Helper\bin\Release\net10.0-windows\ResetExplode.Helper.exe'
$log = Join-Path $PSScriptRoot 's46-log.txt'
$key = -join ((1..32) | ForEach-Object { '{0:x2}' -f (Get-Random -Maximum 256) })
$badKey = -join ((1..32) | ForEach-Object { '00' })

function Cenario($nome, $payload, $chave) {
    $pipe = 'ResetExplode.S46.' + [guid]::NewGuid().ToString('N')
    "=== $nome ===" | Tee-Object -FilePath $log -Append
    $srvLog = "$env:TEMP\s46-srv.txt"
    Remove-Item $srvLog -ErrorAction SilentlyContinue
    $srv = Start-Process $helper -ArgumentList @('serve', $pipe, $key, $srvLog) -Verb RunAs -PassThru
    Start-Sleep -Seconds 3
    & $helper client $pipe $chave $payload 2>&1 | Tee-Object -FilePath $log -Append
    $srv.WaitForExit(35000) | Out-Null
    Get-Content $srvLog -ErrorAction SilentlyContinue | Tee-Object -FilePath $log -Append
}

"Gate S4.6 cross-elevation - $(Get-Date -Format o) - usuario=$env:USERNAME" | Tee-Object -FilePath $log
Cenario '1 Ping cross-elevation (esperado pong)' 'Ping' $key
Cenario '2 HMAC errado (esperado erro:hmac)' 'Ping' $badKey
Cenario '3 Fora da allowlist (esperado erro:allowlist)' 'RunCommand:cmd' $key
"=== fim ===" | Tee-Object -FilePath $log -Append
Write-Host "Log salvo em $log - envie esse arquivo de volta."
