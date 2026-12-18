# Fixtures do relatar-falhas-trx.ps1: pasta inexistente, pasta sem
# TRX, TRX sem falha, TRX com falha (nome e mensagem em uma linha),
# TRX malformado e vários TRX em subpastas. O script relatado roda
# no meio do step de testes: nunca pode sair com erro nem anotar o
# que não falhou. Roda no CI.
$ErrorActionPreference = "Stop"
$script = Join-Path $PSScriptRoot "relatar-falhas-trx.ps1"
$falhas = 0

function Nova-Pasta([string]$Nome) {
  $pasta = Join-Path ([System.IO.Path]::GetTempPath()) ("re-trx-" + $Nome + "-" + [guid]::NewGuid().ToString("N"))
  New-Item -ItemType Directory -Path $pasta -Force | Out-Null
  return $pasta
}

function Trx-ComFalha([string]$Teste, [string]$Mensagem) {
  return @"
<?xml version="1.0" encoding="UTF-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="$Teste" outcome="Failed">
      <Output><ErrorInfo><Message>$Mensagem</Message></ErrorInfo></Output>
    </UnitTestResult>
    <UnitTestResult testName="TesteQuePassou" outcome="Passed" />
  </Results>
</TestRun>
"@
}

function Trx-SemFalha {
  return @"
<?xml version="1.0" encoding="UTF-8"?>
<TestRun xmlns="http://microsoft.com/schemas/VisualStudio/TeamTest/2010">
  <Results>
    <UnitTestResult testName="TesteQuePassou" outcome="Passed" />
  </Results>
</TestRun>
"@
}

function Caso([string]$Nome, [string]$Pasta, [string[]]$DeveConter, [string[]]$NaoDeveConter) {
  $saida = & pwsh -NoProfile -File $script -PastaResultados $Pasta 2>&1 | Out-String
  $ok = $LASTEXITCODE -eq 0
  foreach ($t in $DeveConter) { if ($saida -notlike "*$t*") { $ok = $false } }
  foreach ($t in $NaoDeveConter) { if ($saida -like "*$t*") { $ok = $false } }
  if (-not $ok) {
    Write-Host "::error title=Fixture falhou::$Nome - exit $LASTEXITCODE. Saida: $saida"
    $script:falhas++
  } else { Write-Host "OK $Nome" }
}

$anotacao = "::error title=Teste falhou::"

# Pasta que nem existe: nada anotado, exit 0.
$inexistente = Join-Path ([System.IO.Path]::GetTempPath()) ("re-trx-nada-" + [guid]::NewGuid().ToString("N"))
Caso "pasta inexistente" $inexistente @() @($anotacao)

# Pasta vazia, sem TRX: nada anotado.
$p = Nova-Pasta "vazia"
Caso "sem trx" $p @() @($anotacao)
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

# TRX válido sem nenhuma falha: nada anotado.
$p = Nova-Pasta "semfalha"
Trx-SemFalha | Out-File (Join-Path $p "testes.trx") -Encoding utf8
Caso "trx sem falha" $p @() @($anotacao)
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

# TRX com falha: anota nome e mensagem com as quebras virando espaço;
# quem passou não é anotado.
$p = Nova-Pasta "comfalha"
Trx-ComFalha "TesteQueFalhou" "linha um`nlinha dois" | Out-File (Join-Path $p "testes.trx") -Encoding utf8
Caso "trx com falha" $p @("TesteQueFalhou - linha um linha dois") @("TesteQuePassou")
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

# TRX malformado: ignorado em silêncio, exit 0, nada anotado.
$p = Nova-Pasta "malformado"
"isto nao e um xml de resultados" | Out-File (Join-Path $p "testes.trx") -Encoding utf8
Caso "trx malformado" $p @() @($anotacao)
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

# Vários TRX em subpastas: a falha de cada arquivo é anotada.
$p = Nova-Pasta "multiplos"
$subA = New-Item -ItemType Directory -Path (Join-Path $p "a") -Force
$subB = New-Item -ItemType Directory -Path (Join-Path $p "b") -Force
Trx-ComFalha "FalhaDaParteA" "motivo a" | Out-File (Join-Path $subA.FullName "um.trx") -Encoding utf8
Trx-ComFalha "FalhaDaParteB" "motivo b" | Out-File (Join-Path $subB.FullName "dois.trx") -Encoding utf8
Caso "varios trx" $p @("FalhaDaParteA - motivo a", "FalhaDaParteB - motivo b") @("TesteQuePassou")
Remove-Item $p -Recurse -Force -ErrorAction SilentlyContinue

if ($falhas -gt 0) { Write-Host "$falhas fixture(s) falharam."; exit 1 }
Write-Host "Todas as fixtures de relatar-falhas-trx passaram."
exit 0
