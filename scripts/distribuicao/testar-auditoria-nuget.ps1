# Fixtures da auditoria-nuget.ps1 e do relatar-falhas-trx.ps1 com
# dotnet falso e TRX falso em pasta temporária. Roda no CI.
$ErrorActionPreference = "Stop"
$falhas = 0
$pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-aud-" + [guid]::NewGuid().ToString("N"))
New-Item -ItemType Directory -Path $pasta | Out-Null

# dotnet falso: comportamento vem da variável FIXTURE_AUDITORIA.
$falso = Join-Path $pasta "dotnet-falso.cmd"
@(
  "@echo off",
  "if `"%FIXTURE_AUDITORIA%`"==`"limpo`" echo The given project has no vulnerable packages given the current sources.",
  "if `"%FIXTURE_AUDITORIA%`"==`"vulneravel`" echo Project X has the following vulnerable packages",
  "if `"%FIXTURE_AUDITORIA%`"==`"estranho`" echo saida inesperada",
  "if `"%FIXTURE_AUDITORIA%`"==`"erro`" exit /b 3",
  "exit /b 0"
) | Out-File $falso -Encoding ascii

function CasoAuditoria([string]$Nome, [string]$Modo, [int]$Esperado) {
  $env:FIXTURE_AUDITORIA = $Modo
  $saida = & pwsh -NoProfile -File (Join-Path $PSScriptRoot "auditoria-nuget.ps1") `
    -Projetos "Falso.csproj" -ExecutavelDotnet $falso 2>&1 | Out-String
  if ($LASTEXITCODE -ne $Esperado) {
    Write-Host "::error title=Fixture falhou::$Nome - esperado exit $Esperado, veio $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome (exit $Esperado)" }
}

CasoAuditoria "auditoria limpa aceita" "limpo" 0
CasoAuditoria "pacote vulneravel recusa" "vulneravel" 1
CasoAuditoria "saida estranha recusa" "estranho" 1
CasoAuditoria "erro do dotnet recusa" "erro" 1
Remove-Item Env:FIXTURE_AUDITORIA -ErrorAction SilentlyContinue

# TRX falso com uma falha: o relato precisa nomear o teste.
$resultados = Join-Path $pasta "TestResults"
New-Item -ItemType Directory -Path $resultados | Out-Null
@'
<?xml version="1.0" encoding="UTF-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="MeuTesteQueFalha" outcome="Failed">
      <Output><ErrorInfo><Message>esperado 1, veio 2</Message></ErrorInfo></Output>
    </UnitTestResult>
    <UnitTestResult testName="TesteQuePassa" outcome="Passed" />
  </Results>
</TestRun>
'@ | Out-File (Join-Path $resultados "testes.trx") -Encoding utf8
$relato = & pwsh -NoProfile -File (Join-Path $PSScriptRoot "relatar-falhas-trx.ps1") `
  -PastaResultados $resultados 2>&1 | Out-String
if ($relato -notmatch "MeuTesteQueFalha" -or $relato -match "TesteQuePassa") {
  Write-Host "::error title=Fixture falhou::relato TRX incorreto: $relato"
  $falhas++
} else { Write-Host "OK relato TRX nomeia so a falha" }

Remove-Item $pasta -Recurse -Force -ErrorAction SilentlyContinue
if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures da auditoria/TRX passaram."
exit 0
