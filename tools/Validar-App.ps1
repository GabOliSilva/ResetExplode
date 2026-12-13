# Validacao no PC: App asInvoker + Helper elevado sob demanda.
$ErrorActionPreference = 'Continue'
$raiz = Join-Path $PSScriptRoot '..'
Push-Location $raiz
dotnet build ResetExplode.csproj -c Release
dotnet build ResetExplode.Helper -c Release
$appDir = Join-Path $raiz 'bin\Release\net10.0-windows'
$helperDir = Join-Path $raiz 'ResetExplode.Helper\bin\Release\net10.0-windows'
Copy-Item (Join-Path $helperDir 'ResetExplode.Helper.exe') $appDir -Force
Copy-Item (Join-Path $helperDir '*.dll') $appDir -Force -ErrorAction SilentlyContinue
Write-Host 'Abrindo o App: ele NAO deve pedir UAC ao abrir.'
Start-Process (Join-Path $appDir 'ResetExplode.exe')
Pop-Location
