# Validacao no PC: App asInvoker + Helper elevado sob demanda.
$ErrorActionPreference = 'Stop'
$raiz = Join-Path $PSScriptRoot '..'
Push-Location $raiz
dotnet build ResetExplode.csproj -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build do App falhou; nao vou abrir binario antigo.' }
dotnet build ResetExplode.Helper -c Release
if ($LASTEXITCODE -ne 0) { throw 'Build do Helper falhou; nao vou abrir binario antigo.' }
$appDir = Join-Path $raiz 'bin\Release\net10.0-windows'
$helperDir = Join-Path $raiz 'ResetExplode.Helper\bin\Release\net10.0-windows'
Copy-Item (Join-Path $helperDir 'ResetExplode.Helper.exe') $appDir -Force
Copy-Item (Join-Path $helperDir '*.dll') $appDir -Force
Copy-Item (Join-Path $helperDir 'ResetExplode.Helper.runtimeconfig.json') $appDir -Force
Copy-Item (Join-Path $helperDir 'ResetExplode.Helper.deps.json') $appDir -Force
Write-Host 'Abrindo o App: ele NAO deve pedir UAC ao abrir.'
Start-Process (Join-Path $appDir 'ResetExplode.exe')
Pop-Location
